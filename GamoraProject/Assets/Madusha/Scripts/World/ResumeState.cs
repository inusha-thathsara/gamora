using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// "Continue" picks up exactly where you left off: where you stood, which way you faced, health / stamina /
    /// hunger, the bag, the torch charge, the pickups you already took, the tower repair step, the flares you lit and
    /// the cave puzzle. Saved every 15 s, when the pause menu opens and on quit; applied after the scene loads.
    /// Runtime only - the team's scripts are read and driven through their own public members (and a little
    /// reflection for private setters), never changed.
    /// </summary>
    public class ResumeState : MonoBehaviour
    {
        const string Key = "LastSignal.State";

        [System.Serializable]
        public class Snapshot
        {
            public string scene; public Vector3 pos; public float yaw, pitch;
            public float hp = -1f, stamina = -1f, hunger = -1f, torch = -1f;
            public List<string> items = new();          // "id=count"
            public string openedSupply;
            public List<string> taken = new();          // pickups already collected
            public int towerStep = -1, flares = -1, lockInserted = -1;
            public bool lockSolved, doorOpen;
            public List<string> brokenCrystals = new();
            public List<string> quest = new();          // QuestState flags right now ("TowerActivated=1")
            public int mapOwned = -1;                    // the island map in your hands
            public int flareMask = -1;                   // which helipad flares burn (bit per flare)
            public float holdLeft = -1f;                 // seconds left on HELICOPTER INBOUND (0 = it was already landing)
            public List<int> campBatteries = new();      // night batteries already taken (by index)
        }

        static readonly FieldInfo PitchField = typeof(FirstPersonController).GetField("_pitch", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo PivotField = typeof(FirstPersonController).GetField("cameraPivot", BindingFlags.Instance | BindingFlags.NonPublic);

        public static bool Resuming { get; private set; }
        static Snapshot _pending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Resuming = false; _pending = null; }

        public static Snapshot Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<Snapshot>(json); } catch { return null; }
        }
        public static void Clear() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }

        /// <summary>Called by GameSave.Continue just before it loads the scene.</summary>
        public static bool Prepare(string scene)
        {
            var s = Load();
            if (s == null || s.scene != scene) return false;
            _pending = s; Resuming = true;
            // the latest story progress wins over the one written when the area was entered (tower fixed, map found...)
            if (s.quest != null && s.quest.Count > 0)
                foreach (var e in s.quest)
                {
                    var p = e.Split('='); if (p.Length != 2) continue;
                    var f = typeof(QuestState).GetField(p[0], BindingFlags.Public | BindingFlags.Static);
                    if (f != null && f.FieldType == typeof(bool)) f.SetValue(null, p[1] == "1");
                }
            if (s.mapOwned >= 0) IslandMap.Owned = s.mapOwned == 1;
            return true;
        }

        // ------------------------------------------------------------------ live scene
        FirstPersonController _fpc; PlayerStats _stats; Inventory.Inventory _inv; Camera _cam;
        readonly List<(string key, Component c)> _pickups = new();
        float _nextSave; bool _ready; static readonly FieldInfo PausedField = typeof(Gamora.UI.GameFlowOverlay).GetField("_isPaused", BindingFlags.Instance | BindingFlags.NonPublic);
        bool _wasPaused;

        Canvas _cover; UnityEngine.UI.Image _coverImg;
        void Awake()
        {
            // Continue: keep the screen black until you're standing where you left off (no glimpse of the scene's start)
            if (!Resuming) return;
            _cover = MadushaUI.MakeCanvas(transform, "ResumeCover", 998);
            var b = new GameObject("Black", typeof(RectTransform), typeof(UnityEngine.UI.Image)); b.transform.SetParent(_cover.transform, false);
            MadushaUI.Rect(b, Vector2.zero, Vector2.one); _coverImg = b.GetComponent<UnityEngine.UI.Image>(); _coverImg.color = Color.black; _coverImg.raycastTarget = false;
        }

        IEnumerator FadeCover()
        {
            if (_cover == null) yield break;
            yield return new WaitForSecondsRealtime(0.25f);
            for (float t = 0; t < 0.8f && _coverImg != null; t += Time.unscaledDeltaTime) { _coverImg.color = new Color(0f, 0f, 0f, 1f - t / 0.8f); yield return null; }
            if (_cover != null) Destroy(_cover.gameObject);
        }

        IEnumerator Start()
        {
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _stats = FindAnyObjectByType<PlayerStats>();
            _inv = FindAnyObjectByType<Inventory.Inventory>();
            if (_fpc == null) { if (_cover != null) Destroy(_cover.gameObject); yield break; }
            bool resume = Resuming && _pending != null && _pending.scene == SceneManager.GetActiveScene().name;
            if (resume)
            {
                // straight to the saved spot first (still behind the black), then the rest once things have settled
                var cc = _fpc.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                _fpc.transform.SetPositionAndRotation(_pending.pos + Vector3.up * 0.05f, Quaternion.Euler(0f, _pending.yaw, 0f));
                if (cc) cc.enabled = true;
            }
            for (int i = 0; i < 3; i++) yield return null;            // after camp search / crystals / batteries settle
            Register();
            if (resume) yield return Apply(_pending);
            else while (!_fpc.enabled) yield return null;              // after any arrival cutscene
            Resuming = false; _pending = null;
            StartCoroutine(FadeCover());
            _ready = true; _nextSave = Time.unscaledTime + 5f;
        }

        void Update()
        {
            if (!_ready) return;
            bool paused = false;
            var o = FindAnyObjectByType<Gamora.UI.GameFlowOverlay>();
            if (o != null && PausedField != null) paused = (bool)PausedField.GetValue(o);
            if (paused && !_wasPaused) Save();                         // opening the pause menu saves
            _wasPaused = paused;
            if (Time.unscaledTime > _nextSave) { _nextSave = Time.unscaledTime + 15f; Save(); }
        }

        void OnApplicationQuit() { if (_ready) Save(); }

        static string Key3(Component c)
        {
            var p = c.transform.position;
            return $"{c.GetType().Name}:{c.gameObject.name}:{Mathf.RoundToInt(p.x * 2)},{Mathf.RoundToInt(p.y * 2)},{Mathf.RoundToInt(p.z * 2)}";
        }

        LootContainer _lockedSupply;

        void Register()
        {
            if (gameObject.scene.name == "Beach")
                _lockedSupply = System.Array.Find(FindObjectsByType<LootContainer>(), c => c.IsLockedSupply);
            _pickups.Clear();
            foreach (var p in FindObjectsByType<PickupItem>()) _pickups.Add((Key3(p), p));
            foreach (var p in FindObjectsByType<MadushaPickup>()) _pickups.Add((Key3(p), p));
            foreach (var p in FindObjectsByType<CampBattery>()) _pickups.Add((Key3(p), p));
            foreach (var p in FindObjectsByType<IslandMapPickup>()) _pickups.Add((Key3(p), p));
        }

        bool Taken(Component c)
        {
            if (c == null || !c.gameObject.activeInHierarchy) return true;
            if (c is PickupItem pi && pi.IsCollected) return true;
            if (c is CampBattery cb && cb.Taken) return true;
            return false;
        }

        // ------------------------------------------------------------------ save
        public void Save()
        {
            if (Benchmark.Running) return;                             // a benchmark run never touches your save
            if (_fpc == null || _stats == null || _stats.IsDead || QuestState.Escaped) return;
            var s = new Snapshot { scene = SceneManager.GetActiveScene().name };
            if (_lockedSupply && _lockedSupply.IsOpened) s.openedSupply = _lockedSupply.name;
            s.pos = _fpc.transform.position; s.yaw = _fpc.transform.eulerAngles.y;
            if (PitchField != null) s.pitch = (float)PitchField.GetValue(_fpc);   // the controller's own look angle
            else { var cam = Camera.main; if (cam != null && cam.transform.IsChildOf(_fpc.transform)) s.pitch = Mathf.DeltaAngle(0f, cam.transform.localEulerAngles.x); }
            s.hp = _stats.Health; s.stamina = _stats.Stamina; s.hunger = _stats.Hunger;
            if (TorchBattery.I != null) s.torch = TorchBattery.I.charge;
            if (_inv != null) foreach (var kv in _inv.Items) s.items.Add(kv.Key + "=" + kv.Value);
            foreach (var (key, c) in _pickups) if (Taken(c)) s.taken.Add(key);
            var tower = FindAnyObjectByType<TowerRepairController>(); if (tower != null) s.towerStep = (int)tower.CurrentStep;
            if (SceneManager.GetActiveScene().name == "ArmyCamp")
            {
                s.flares = RescueFlow.FlaresLit;
                s.flareMask = RescueFlow.LitMask();
                s.holdLeft = RescueFlow.RemainingForSave;
                for (int i = 0; i < CampNight.Batteries.Count; i++) { var b = CampNight.Batteries[i]; if (b == null || b.Taken) s.campBatteries.Add(i); }
            }
            var sl = FindAnyObjectByType<SymbolLock>(); if (sl != null) { s.lockInserted = sl.Inserted; s.lockSolved = sl.Solved; }
            var door = FindAnyObjectByType<CrystalDoor>(); if (door != null) s.doorOpen = door.IsOpen;
            foreach (var pc in FindObjectsByType<PuzzleCrystal>()) if (pc.IsLit) s.brokenCrystals.Add(pc.gameObject.name + "@" + Key3(pc));
            foreach (var f in typeof(QuestState).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (f.FieldType == typeof(bool)) s.quest.Add(f.Name + "=" + ((bool)f.GetValue(null) ? 1 : 0));
            s.mapOwned = IslandMap.Owned ? 1 : 0;
            // The finale temporarily clears TowerActivated for two frames during landing.
            if ((s.towerStep >= (int)TowerRepairStep.Completed || s.holdLeft >= 0f) && !QuestState.TowerActivated) s.quest.Add("TowerActivated=1");
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(s)); PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ restore
        IEnumerator Apply(Snapshot s)
        {
            // where you stood
            var cc = _fpc.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            _fpc.transform.SetPositionAndRotation(s.pos + Vector3.up * 0.05f, Quaternion.Euler(0f, s.yaw, 0f));
            if (cc) cc.enabled = true;
            Look(s);
            if (!_fpc.enabled) StartCoroutine(LookWhenControl(s));                    // a cutscene still running: set it again after
            // how you were
            if (s.hp > 0f) Set(_stats, "Health", Mathf.Min(s.hp, _stats.MaxHealth));
            if (s.stamina >= 0f) Set(_stats, "Stamina", Mathf.Min(s.stamina, _stats.MaxStamina));
            if (s.hunger >= 0f) Set(_stats, "Hunger", Mathf.Min(s.hunger, _stats.MaxHunger));
            _stats.Heal(0.001f);                                                       // refresh the HUD bars
            if (TorchBattery.I != null && s.torch >= 0f) TorchBattery.I.charge = s.torch;
            // the bag
            if (_inv != null)
            {
                var want = new Dictionary<string, int>();
                foreach (var e in s.items) { var p = e.Split('='); if (p.Length == 2 && int.TryParse(p[1], out var n)) want[p[0]] = n; }
                foreach (var id in new List<string>(_inv.Items.Keys)) { int have = _inv.GetCount(id); int w = want.TryGetValue(id, out var x) ? x : 0; if (have > w) _inv.Remove(id, have - w); }
                foreach (var kv in want) { int have = _inv.GetCount(kv.Key); if (kv.Value > have) _inv.Add(kv.Key, kv.Value - have); }
                QuestState.SavedInventoryCounts.Clear(); foreach (var kv in want) QuestState.SavedInventoryCounts[kv.Key] = kv.Value;
            }
            // Both keys are permanent. This also recognizes saves from before the lock puzzle.
            if (s.scene == "Beach" && _inv != null && _inv.Has("torch") && _inv.Has("military_radio"))
                foreach (var crate in FindObjectsByType<LootContainer>())
                    if (crate.IsEquipmentCrate) crate.RestoreOpened();
            if (_lockedSupply && _lockedSupply.name == s.openedSupply) _lockedSupply.RestoreOpened();
            // what you already picked up stays picked up
            var taken = new HashSet<string>(s.taken);
            foreach (var (key, c) in _pickups) if (c != null && taken.Contains(key)) c.gameObject.SetActive(false);
            // the cave puzzle
            var broken = new HashSet<string>(s.brokenCrystals);
            foreach (var pc in FindObjectsByType<PuzzleCrystal>()) if (broken.Contains(pc.gameObject.name + "@" + Key3(pc))) pc.RestoreBroken();
            var sl = FindAnyObjectByType<SymbolLock>();
            if (sl != null && s.lockInserted > 0)
            {
                Set(sl, "Inserted", Mathf.Min(s.lockInserted, sl.shardsNeeded));
                if (s.lockInserted >= sl.shardsNeeded) sl.Power();
                if (s.lockSolved) Set(sl, "Solved", true);
            }
            var door = FindAnyObjectByType<CrystalDoor>(); if (door != null && s.doorOpen) door.OpenDoor();
            // the tower
            var tower = FindAnyObjectByType<TowerRepairController>();
            if (tower != null && s.towerStep > (int)tower.CurrentStep && s.towerStep < (int)TowerRepairStep.Completed) yield return TowerTo(tower, (TowerRepairStep)s.towerStep);
            // a finished tower comes back finished (QuestState.TowerActivated is restored in Prepare, so the tower's own Start
            // already lit it; this covers a tower that started before the flag was set)
            if (tower != null && s.towerStep >= (int)TowerRepairStep.Completed && tower.CurrentStep < TowerRepairStep.Completed)
            {
                QuestState.TowerActivated = true;
                Set(tower, "CurrentStep", TowerRepairStep.Completed);
                typeof(TowerRepairController).GetMethod("ApplyVisualState", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(tower, null);
                QuestState.NotifyChanged();
            }
            // the night: batteries already taken stay taken
            if (s.campBatteries != null && s.campBatteries.Count > 0) CampNight.RestoreTaken(s.campBatteries);
            // the flares: the same ones burn again, quietly, and the rescue countdown carries on from where it was
            int mask = s.flareMask >= 0 ? s.flareMask : (s.flares > 0 ? (1 << Mathf.Min(s.flares, 3)) - 1 : 0);
            if (mask != 0 && RescueFlow.I != null) RescueFlow.I.Restore(mask, s.holdLeft);
            MadushaScreenFX.I.Message("...where was I.", 2f);
        }

        void Look(Snapshot s)
        {
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, s.pitch), -85f, 85f);
            if (PitchField != null) PitchField.SetValue(_fpc, pitch);                 // otherwise the controller snaps it back next frame
            var pivot = PivotField != null ? PivotField.GetValue(_fpc) as Transform : null;
            if (pivot == null) { var cam = Camera.main; if (cam != null && cam.transform.IsChildOf(_fpc.transform)) pivot = cam.transform; }
            if (pivot != null) pivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        IEnumerator LookWhenControl(Snapshot s)
        {
            for (float t = 0; t < 30f && _fpc != null && !_fpc.enabled; t += Time.unscaledDeltaTime) yield return null;
            if (_fpc == null || !_fpc.enabled) yield break;
            var cc = _fpc.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            _fpc.transform.SetPositionAndRotation(s.pos + Vector3.up * 0.05f, Quaternion.Euler(0f, s.yaw, 0f));
            if (cc) cc.enabled = true;
            Look(s);
        }

        static IEnumerator TowerTo(TowerRepairController tower, TowerRepairStep step)
        {
            Set(tower, "CurrentStep", step);
            var F = BindingFlags.Instance | BindingFlags.NonPublic;
            if (step > TowerRepairStep.ConnectPowerCable) (typeof(TowerRepairController).GetField("connectedPowerCable", F)?.GetValue(tower) as GameObject)?.SetActive(true);
            if (step > TowerRepairStep.FixShortCircuit)
            {
                (typeof(TowerRepairController).GetField("insertedFuseVisual", F)?.GetValue(tower) as GameObject)?.SetActive(true);
                (typeof(TowerRepairController).GetField("shortCircuitSparks", F)?.GetValue(tower) as ParticleSystem)?.Stop();
            }
            var ev = typeof(TowerRepairController).GetField("OnStepChanged", F)?.GetValue(tower) as System.Action<TowerRepairStep>;
            ev?.Invoke(step);
            yield return null;
        }

        static void Set(object target, string prop, object value)
        {
            var f = target.GetType().GetField($"<{prop}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) f.SetValue(target, value);
        }
    }
}
