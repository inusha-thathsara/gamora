using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// A small gold marker on screen that points to the NEXT thing to do in the team's scenes
    /// (Beach crates / jungle gate, Army Camp supply crates / tower trail / helipad, each Tower repair device in order),
    /// with its name and distance. At the edge of the screen it turns into an arrow. [G] hides / shows it.
    /// It only READS the team's objects (QuestState, crates, tower controller) - nothing of theirs is changed.
    /// </summary>
    public class ObjectiveGuide : MonoBehaviour
    {
        static bool _hidden;
        FirstPersonController _fpc; Camera _cam; Gamora.Inventory.Inventory _inv;
        RectTransform _canvasRect, _marker, _arrow; TextMeshProUGUI _label; CanvasGroup _group;
        Transform _target; string _text = ""; float _nextSearch; string _scene;

        void Start()
        {
            _scene = SceneManager.GetActiveScene().name;
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _inv = _fpc != null ? _fpc.GetComponent<Gamora.Inventory.Inventory>() : null;
            if (_inv == null) _inv = FindAnyObjectByType<Gamora.Inventory.Inventory>();
            Build();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.gKey.wasPressedThisFrame && _fpc != null && _fpc.enabled)
            {
                _hidden = !_hidden;
                MadushaScreenFX.I.Message(MadushaUI.Keys(_hidden ? "Guide hidden   [G] show" : "Guide on   [G] hide"), 1.4f);
            }
            if (Time.time > _nextSearch) { _nextSearch = Time.time + 0.5f; _target = FindTarget(out _text); }
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
        }

        void LateUpdate()
        {
            bool show = !_hidden && _target != null && _cam != null && _fpc != null && _fpc.enabled && Time.timeScale > 0f
                        && !(MadushaScreenFX.Exists && MadushaScreenFX.I.NoteOpen) && !(IslandMap.I != null && IslandMap.I.IsOpen);
            float dist = show ? Vector3.Distance(_fpc.transform.position, _target.position) : 0f;
            float want = show ? Mathf.Clamp01((dist - 2.5f) / 3f) : 0f;                      // fades out when you're there
            _group.alpha = Mathf.MoveTowards(_group.alpha, want, Time.unscaledDeltaTime * 3f);
            if (_group.alpha <= 0.001f || _target == null || _cam == null) return;

            var world = _target.position + Vector3.up * 1.6f;
            var sp = _cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
            var centre = new Vector2(Screen.width, Screen.height) * 0.5f;
            var d = new Vector2(sp.x, sp.y) - centre;
            var half = centre - new Vector2(70f, 70f);
            bool off = behind || Mathf.Abs(d.x) > half.x || Mathf.Abs(d.y) > half.y;
            if (off)
            {
                if (behind && d.sqrMagnitude < 1f) d = Vector2.down;
                float k = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(d.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                d *= k;
            }
            var screen = centre + d;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out var local);
            _marker.anchoredPosition = local;
            _arrow.gameObject.SetActive(off);
            if (off) _arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            _label.text = $"{_text}\n<size=80%><color=#D8D2C0>{Mathf.RoundToInt(dist)} m</color></size>";
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.08f;
            _marker.localScale = Vector3.one * pulse;
        }

        // ---------------- what to do next ----------------
        bool Has(string id) => _inv != null && _inv.Has(id);

        Transform FindTarget(out string text)
        {
            text = "";
            switch (_scene)
            {
                case "Beach":
                    if (!QuestState.HasTorch && !Has("torch"))
                    {
                        var crate = NearestClosedCrate(null);
                        if (crate != null) { text = "Search the crates"; return crate; }
                    }
                    { var g = FindAnyObjectByType<JungleEntranceGate>(); if (g != null) { text = "Into the jungle"; return g.transform; } }
                    return null;

                case "ArmyCamp":
                    if (RescueFlow.Pending || CampNight.HoldOut)
                    {
                        var bat = CampNight.BatteryToFind(_fpc != null ? _fpc.transform.position : Vector3.zero);
                        if (bat != null) { text = "Torch dying - find a battery"; return bat; }
                    }
                    if (CampNight.HoldOut)
                    {
                        var hpad = Named("Helipad_Ring") ?? Named("Helipad");
                        text = $"Survive - helicopter in {Mathf.CeilToInt(CampNight.HoldLeft)}s"; return hpad;
                    }
                    if (RescueFlow.Pending)
                    {
                        Transform best = null; float bd = float.MaxValue; var me = _fpc != null ? _fpc.transform.position : Vector3.zero;
                        foreach (var fl in RescueFlow.Flares)
                        {
                            if (fl == null || fl.GetComponent<RescueFlare>().Lit) continue;
                            float dd = (fl.position - me).sqrMagnitude; if (dd < bd) { bd = dd; best = fl; }
                        }
                        text = $"Light the flares ({RescueFlow.FlaresLit}/3)"; return best;
                    }
                    if (QuestState.TowerActivated)
                    {
                        var pad = Named("Helipad_Ring") ?? Named("Helipad");
                        text = "Helipad - wait for the rescue"; return pad;
                    }
                    bool fuel = QuestState.HasFuel || Has("fuel"), cable = QuestState.HasPowerCable || Has("power_cable");
                    if (!fuel && CampSearch.Fuel != null && !CampSearch.Fuel.GetComponent<PickupItem>().IsCollected) { text = "Fuel can - search the far tent"; return CampSearch.Fuel; }
                    if (!cable && CampSearch.Cable != null && !CampSearch.Cable.GetComponent<PickupItem>().IsCollected) { text = "Power cable - search the tents"; return CampSearch.Cable; }
                    if (!fuel || !cable)
                    {
                        var crate = NearestClosedCrate(!fuel ? "fuel" : "power_cable") ?? NearestClosedCrate(null);
                        if (crate != null) { text = !fuel && !cable ? "Supply Shed - fuel & cable" : !fuel ? "Find the fuel can" : "Find the power cable"; return crate; }
                    }
                    { var g = FindAnyObjectByType<TowerEntranceGate>(); if (g != null) { text = "Trail to the radio tower"; return g.transform; } }
                    return null;

                case "TowerSite":
                    var ctrl = FindAnyObjectByType<TowerRepairController>();
                    if (ctrl == null) return null;
                    if (ctrl.CurrentStep == TowerRepairStep.Completed)
                    {
                        if (TowerStory.DetourNext != null) { text = "Trail blocked - follow the green glow sticks"; return TowerStory.DetourNext; }
                        var back = FindAnyObjectByType<ArmyCampReturnGate>();
                        text = "Back down to the camp"; return back != null ? back.transform : null;
                    }
                    var want = ctrl.CurrentStep switch
                    {
                        TowerRepairStep.RefuelGenerator => TowerDeviceType.Generator,
                        TowerRepairStep.ConnectPowerCable => TowerDeviceType.Generator,
                        TowerRepairStep.FixShortCircuit => TowerDeviceType.BreakerBox,
                        _ => TowerDeviceType.RadioConsole,
                    };
                    text = ctrl.CurrentStep switch
                    {
                        TowerRepairStep.RefuelGenerator => "Generator - pour in the fuel",
                        TowerRepairStep.ConnectPowerCable => "Generator - splice in the cable",
                        TowerRepairStep.FixShortCircuit => "Breaker box - isolate, change the fuse",
                        TowerRepairStep.TuneFrequency => "Radio console - tune 142.8",
                        _ => "Radio console - press the red button",
                    };
                    foreach (var dev in FindObjectsByType<TowerStepInteractable>())
                        if (DeviceType(dev) == want) return dev.transform;
                    return null;
            }
            return null;
        }

        static readonly FieldInfo DeviceField = typeof(TowerStepInteractable).GetField("deviceType", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo LootField = typeof(LootContainer).GetField("loot", BindingFlags.Instance | BindingFlags.NonPublic);
        static TowerDeviceType DeviceType(TowerStepInteractable t) => DeviceField != null ? (TowerDeviceType)DeviceField.GetValue(t) : TowerDeviceType.Generator;

        Transform NearestClosedCrate(string withItem)
        {
            Transform best = null; float bestD = float.MaxValue;
            var from = _fpc != null ? _fpc.transform.position : Vector3.zero;
            foreach (var c in FindObjectsByType<LootContainer>())
            {
                if (c.IsOpened) continue;
                if (withItem != null && !Contains(c, withItem)) continue;
                float dd = (c.transform.position - from).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = c.transform; }
            }
            return best;
        }

        static bool Contains(LootContainer c, string item)
        {
            if (LootField == null) return false;
            if (LootField.GetValue(c) is System.Collections.Generic.List<LootEntry> list)
                foreach (var e in list) if (e.itemId == item) return true;
            return false;
        }

        static Transform Named(string name)
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in go.GetComponentsInChildren<Transform>())
                    if (t.name.StartsWith(name)) return t;
            return null;
        }

        // ---------------- UI ----------------
        void Build()
        {
            var canvas = MadushaUI.MakeCanvas(transform, "ObjectiveGuide", 506);
            _canvasRect = (RectTransform)canvas.transform;
            _group = canvas.gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f; _group.blocksRaycasts = false;
            var m = new GameObject("Marker", typeof(RectTransform)); m.transform.SetParent(canvas.transform, false);
            _marker = (RectTransform)m.transform; _marker.anchorMin = _marker.anchorMax = new Vector2(0.5f, 0.5f); _marker.sizeDelta = new Vector2(260f, 90f);
            var dia = MadushaUI.Line(m.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), MadushaUI.Gold);
            dia.rectTransform.sizeDelta = new Vector2(16f, 16f); dia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var ring = MadushaUI.Line(m.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0f, 0f, 0f, 0.55f));
            ring.rectTransform.sizeDelta = new Vector2(24f, 24f); ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f); ring.transform.SetAsFirstSibling();
            var a = new GameObject("Arrow", typeof(RectTransform)); a.transform.SetParent(m.transform, false);
            _arrow = (RectTransform)a.transform; _arrow.anchorMin = _arrow.anchorMax = new Vector2(0.5f, 0.5f); _arrow.sizeDelta = new Vector2(10f, 10f);
            var tip = MadushaUI.Line(a.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), MadushaUI.Gold);
            tip.rectTransform.sizeDelta = new Vector2(10f, 10f); tip.rectTransform.anchoredPosition = new Vector2(0f, 22f); tip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _label = MadushaUI.Text(m.transform, new Vector2(0f, -0.55f), new Vector2(1f, 0.3f), 20, MadushaUI.Cream, FontStyles.Bold);
        }
    }
}
