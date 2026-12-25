using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// The Army Camp after the tower: the lights die and it's pitch black. The torch is nearly flat, two batteries
    /// are somewhere in the camp, and the Walker hunts you in the dark. Looking at it does nothing here: you have to
    /// hold the torch beam on it until it burns away. If it reaches you it hits hard (three hits and you're dead).
    /// After the third flare there is a 60 second hold-out while the helicopter circles in, before it lands.
    /// Runtime only - nothing in the team's scene or scripts is changed.
    /// </summary>
    public class CampNight : MonoBehaviour
    {
        public static CampNight I { get; private set; }
        public static bool HoldOut { get; private set; }
        public static float HoldLeft { get; private set; }
        public static readonly List<CampBattery> Batteries = new();

        static readonly HashSet<int> _resumeTaken = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { I = null; HoldOut = false; HoldLeft = 0f; Batteries.Clear(); _resumeTaken.Clear(); }

        /// <summary>Continue: the night batteries you already took don't come back.</summary>
        public static void RestoreTaken(IEnumerable<int> taken)
        {
            _resumeTaken.Clear(); foreach (var i in taken) _resumeTaken.Add(i);
            if (Batteries.Count > 0) RemoveTaken();                  // already placed: take them away now
        }

        static void RemoveTaken()
        {
            foreach (var i in _resumeTaken) if (i >= 0 && i < Batteries.Count && Batteries[i] != null) Batteries[i].Remove();
            _resumeTaken.Clear();
        }

        static readonly Color AmbNight = new Color(0.012f, 0.014f, 0.02f);
        static readonly Color FogNight = new Color(0.008f, 0.01f, 0.014f);
        const float DenNight = 0.045f;

        FirstPersonController _fpc; PlayerStats _stats; PlayerEquipment _eq; CampWalker _walker; Watchers _watchers;
        bool _dark, _firstHunt = true; float _darkK, _nextHunt = float.MaxValue;
        Color _amb0, _fog0; float _den0, _refl0; UnityEngine.Rendering.AmbientMode _ambMode0;
        readonly List<(Light l, float i)> _dimmed = new();
        TextMeshProUGUI _timer; Canvas _timerCanvas;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) { I = null; Batteries.Clear(); _resumeTaken.Clear(); } HoldOut = false; }

        /// <summary>Called by RescueFlow once the arrival cutscene is over and you have control.</summary>
        public void Begin()
        {
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _stats = FindAnyObjectByType<PlayerStats>();
            _eq = FindAnyObjectByType<PlayerEquipment>();
            _walker = CampWalker.Make();
            _walker.Done = () => _nextHunt = Time.time + (HoldOut ? Random.Range(3.5f, 6f) : Random.Range(6f, 10f));
            PlaceBatteries();
            foreach (var n in new[] { "holdout_music", "ending_music" }) { var c = StoryFX.Sfx(n); if (c != null) c.LoadAudioData(); }   // no load stall later
            StartCoroutine(GoDark());
            _nextHunt = Time.time + 12f;
            _watchers = Watchers.Spawn(transform, 5);
        }

        // ---------------- darkness ----------------
        IEnumerator GoDark()
        {
            _amb0 = RenderSettings.ambientLight; _fog0 = RenderSettings.fogColor; _den0 = RenderSettings.fogDensity;
            _refl0 = RenderSettings.reflectionIntensity; _ambMode0 = RenderSettings.ambientMode;
            var torch = _eq != null ? _eq.TorchLight : null;
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l == null || l == torch || l.type == LightType.Directional) continue;
                if (l.GetComponentInParent<RescueFlare>() != null || l.GetComponentInParent<CampBattery>() != null) continue;
                _dimmed.Add((l, l.intensity));
            }
            var sun = RenderSettings.sun; float sun0 = sun != null ? sun.intensity : 0f;
            yield return new WaitForSeconds(1.5f);
            AudioLibrary.Play2D("Tower/sfx_electric_spark", 0.6f, 0.6f, 0.7f);
            MadushaScreenFX.I.Message("The camp lights die... It's pitch black. Keep the torch alive.", 3.5f);
            _dark = true;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                _darkK = t / 4f;
                if (sun != null) sun.intensity = Mathf.Lerp(sun0, 0.02f, _darkK);
                foreach (var (l, i) in _dimmed) if (l != null) l.intensity = Mathf.Lerp(i, i * 0.15f, _darkK) * (Random.value < 0.15f * (1f - _darkK) ? 0.2f : 1f);
                yield return null;
            }
            _darkK = 1f;
            if (sun != null) sun.intensity = 0.02f;
        }

        void EnforceDark()
        {
            RenderSettings.ambientLight = Color.Lerp(_amb0, AmbNight, _darkK);
            RenderSettings.fogColor = Color.Lerp(_fog0, FogNight, _darkK);
            RenderSettings.fogDensity = Mathf.Lerp(_den0, DenNight, _darkK);
            RenderSettings.reflectionIntensity = Mathf.Lerp(_refl0, 0.12f, _darkK);
        }

        /// <summary>The rescue is landing: let the world come back a little and call the Walker off.</summary>
        public void EndNight()
        {
            HoldOut = false; _dark = false; _nextHunt = float.MaxValue;
            if (_walker != null) _walker.Abort();
            if (_watchers != null) _watchers.gameObject.SetActive(false);
            foreach (var (l, i) in _dimmed) if (l != null) l.intensity = i;
            RenderSettings.ambientMode = _ambMode0; RenderSettings.ambientLight = Color.Lerp(_amb0, AmbNight, 0.5f);
            RenderSettings.reflectionIntensity = _refl0;
            if (_timerCanvas != null) Destroy(_timerCanvas.gameObject);
        }

        // ---------------- hold-out ----------------
        public void StartHoldOut(float seconds)
        {
            HoldOut = true; HoldLeft = seconds;
            _nextHunt = Mathf.Min(_nextHunt, Time.time + 4f);
            _timerCanvas = MadushaUI.MakeCanvas(transform, "HoldOutTimer", 470);
            _timer = MadushaUI.Text(_timerCanvas.transform, new Vector2(0.3f, 0.86f), new Vector2(0.7f, 0.95f), 30, MadushaUI.Cream, FontStyles.Bold);
        }

        void Update()
        {
            if (_dark) EnforceDark();
            if (HoldOut)
            {
                HoldLeft = Mathf.Max(0f, HoldLeft - Time.deltaTime);
                if (_timer != null)
                {
                    bool blink = HoldLeft < 10f && Mathf.Repeat(Time.time, 0.8f) < 0.4f;
                    _timer.text = $"<color=#FF5A4A>HELICOPTER INBOUND</color>  {(int)HoldLeft / 60}:{(int)HoldLeft % 60:00}\n<size=20>{(blink ? "" : "Survive. Keep the light on them.")}</size>";
                }
            }
            if (_walker == null || _walker.Active || _fpc == null || _stats == null) return;
            if (_stats.IsDead || !_fpc.enabled || QuestState.Escaped || Benchmark.Running) return;
            if (Time.time < _nextHunt) return;
            _nextHunt = float.MaxValue;
            bool torchOk = TorchBattery.I == null || TorchBattery.I.charge > 0.01f;
            if (_firstHunt)
            {
                _firstHunt = false;
                _walker.FirstSighting = true;
                MadushaScreenFX.I.Message(torchOk ? MadushaUI.Keys("Shine the torch [F] on it - keep the light on it!") : "The torch is dead... find a battery!", 4f);
            }
            _walker.Hunt(_fpc.transform, _stats, _eq);
        }

        // ---------------- batteries ----------------
        void PlaceBatteries()
        {
            Batteries.Clear();
            Vector3 from = new Vector3(0f, 1.15f, 41.5f);            // the camp's north edge (where the night starts): same spots every time
            var tents = new List<Transform>();
            var dress = GameObject.Find("MadushaDressing");
            var tr = dress != null ? dress.transform.Find("Tents") : null;
            if (tr != null) foreach (Transform t in tr) tents.Add(t);
            var spots = new List<Vector3>();
            if (tents.Count >= 2)
            {
                tents.Sort((a, b) => (b.position - from).sqrMagnitude.CompareTo((a.position - from).sqrMagnitude));
                var a1 = tents[0]; Transform a2 = null; float best = -1f;
                foreach (var t in tents) { float d = (t.position - a1.position).sqrMagnitude; if (t != a1 && d > best) { best = d; a2 = t; } }
                var mid = (a1.position + a2.position) * 0.5f;
                spots.Add(CampSearch.Outside(a1, mid, 40f, out _));
                spots.Add(CampSearch.Outside(a2, mid, -40f, out _));
            }
            else
            {
                for (int i = 0; i < 2; i++)
                {
                    float ang = i * 180f + 60f;
                    var p = from + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 22f;
                    spots.Add(StoryFX.Ground(p, out var g, out _) ? g : p);
                }
            }
            foreach (var s in spots)
            {
                var go = new GameObject("CampBattery"); go.transform.position = s + Vector3.up * 0.05f;
                Batteries.Add(go.AddComponent<CampBattery>());
            }
            if (_resumeTaken.Count > 0) RemoveTaken();
        }

        /// <summary>For the objective marker: the torch is low and there is still a battery lying around.</summary>
        public static Transform BatteryToFind(Vector3 me)
        {
            var tb = TorchBattery.I;
            if (tb == null || tb.charge > 0.25f) return null;
            var inv = FindAnyObjectByType<Inventory.Inventory>();
            if (inv != null && inv.Has("battery")) return null;
            Transform best = null; float bd = float.MaxValue;
            foreach (var b in Batteries)
            {
                if (b == null || b.Taken) continue;
                if (HoldOut && RescueFlow.Flares.Count > 0 && (b.transform.position - RescueFlow.Flares[0].position).magnitude > 30f) continue;
                float d = (b.transform.position - me).sqrMagnitude; if (d < bd) { bd = d; best = b.transform; }
            }
            return best;
        }
    }

    /// <summary>A torch battery lying in the camp. [E] puts it in the bag; use it with [Tab] -> [U].</summary>
    public class CampBattery : MonoBehaviour, IInteractable
    {
        public bool Taken { get; private set; }
        public string PromptText => Taken ? string.Empty : "Pick up Battery";
        Light _glint;

        void Start()
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder); body.name = "Cell";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(transform, false); body.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            body.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 90f); body.transform.localScale = new Vector3(0.07f, 0.06f, 0.07f);
            var m = StoryFX.Lit(new Color(0.12f, 0.35f, 0.16f)); if (m != null) body.GetComponent<Renderer>().sharedMaterial = m;
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cap.name = "Cap";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(body.transform, false); cap.transform.localPosition = new Vector3(0f, 1.05f, 0f); cap.transform.localScale = new Vector3(0.45f, 0.12f, 0.45f);
            var mc = StoryFX.Lit(new Color(0.8f, 0.6f, 0.3f)); if (mc != null) { mc.SetFloat("_Metallic", 0.9f); cap.GetComponent<Renderer>().sharedMaterial = mc; }
            var col = gameObject.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 0.6f; col.center = Vector3.up * 0.1f;
            var lg = new GameObject("Glint"); lg.transform.SetParent(transform, false); lg.transform.localPosition = Vector3.up * 0.35f;
            _glint = lg.AddComponent<Light>(); _glint.type = LightType.Point; _glint.range = 1.6f; _glint.intensity = 0.5f; _glint.color = new Color(0.55f, 1f, 0.6f); _glint.shadows = LightShadows.None;
        }

        void Update() { if (!Taken && _glint != null) _glint.intensity = Mathf.PingPong(Time.time * 0.8f, 0.6f) + 0.15f; }

        /// <summary>Continue: it was already picked up before.</summary>
        public void Remove() { Taken = true; Destroy(gameObject); }

        public void Interact(GameObject interactor)
        {
            if (Taken) return;
            Taken = true;
            var inv = interactor != null ? interactor.GetComponent<Inventory.Inventory>() : null;
            if (inv == null) inv = FindAnyObjectByType<Inventory.Inventory>();
            if (inv != null) inv.Add("battery", 1);
            CampAudioSynth.Instance?.PlayPickup();
            MadushaScreenFX.I.Message(MadushaUI.Keys("Battery! [Tab] then [U] to recharge the torch."), 3f);
            Destroy(gameObject);
        }
    }

    /// <summary>The Walker, camp version: it only dies in the torch beam.</summary>
    public class CampWalker : MonoBehaviour
    {
        public bool Active { get; private set; }
        public System.Action Done;
        public float speed = 6.2f;
        const float BurnNeeded = 1.5f;

        Renderer[] _rends; Material _skin; Light _eyes; AudioSource _steps; ParticleSystem _smoke;
        Transform _player; PlayerStats _stats; PlayerEquipment _eq;
        float _burn; Coroutine _run; static bool _burnedOnce; int _hits;
        readonly List<Material> _mats = new();
        public bool FirstSighting;

        public static CampWalker Make()
        {
            var root = new GameObject("CampWalker");
            var w = root.AddComponent<CampWalker>();
            w._skin = StoryFX.Lit(new Color(0.035f, 0.032f, 0.03f));
            if (w._skin != null) { w._skin.SetFloat("_Smoothness", 0.05f); w._skin.EnableKeyword("_EMISSION"); w._skin.SetColor("_EmissionColor", Color.black); }
            void Part(PrimitiveType t, Vector3 p, Vector3 s, Vector3 rot, Material m)
            {
                var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false); g.transform.localPosition = p; g.transform.localScale = s; g.transform.localRotation = Quaternion.Euler(rot);
                var r = g.GetComponent<Renderer>(); if (m != null) r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // the same creature as in the jungle (Walker.fbx); a primitive stand-in only if the model can't be loaded
            float headY = 2.35f;
            var src = Resources.Load<GameObject>("MadushaWorld/Walker");
            if (src != null)
            {
                var model = Instantiate(src, root.transform, false); model.name = "Model";
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                w._mats.Clear();
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.materials;                                       // instanced, so the burn glow is only on this one
                    foreach (var m in ms) { m.EnableKeyword("_EMISSION"); w._mats.Add(m); }
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var bb = new Bounds(root.transform.position, Vector3.zero); bool any = false;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) { if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds); }
                if (any) headY = bb.max.y - root.transform.position.y - 0.25f;
            }
            else
            {
                Part(PrimitiveType.Capsule, new Vector3(0f, 1.15f, 0f), new Vector3(0.5f, 1.05f, 0.36f), Vector3.zero, w._skin);
                Part(PrimitiveType.Sphere, new Vector3(0f, 2.3f, 0.04f), new Vector3(0.3f, 0.4f, 0.32f), Vector3.zero, w._skin);
                Part(PrimitiveType.Capsule, new Vector3(-0.34f, 1.15f, 0.1f), new Vector3(0.12f, 0.7f, 0.12f), new Vector3(-12f, 0f, 6f), w._skin);
                Part(PrimitiveType.Capsule, new Vector3(0.34f, 1.15f, 0.1f), new Vector3(0.12f, 0.7f, 0.12f), new Vector3(-12f, 0f, -6f), w._skin);
                var eye = StoryFX.Unlit(new Color(1f, 0.12f, 0.08f));
                Part(PrimitiveType.Sphere, new Vector3(-0.07f, 2.34f, 0.17f), Vector3.one * 0.045f, Vector3.zero, eye);
                Part(PrimitiveType.Sphere, new Vector3(0.07f, 2.34f, 0.17f), Vector3.one * 0.045f, Vector3.zero, eye);
                if (w._skin != null) w._mats.Add(w._skin);
            }
            var lg = new GameObject("Eyes"); lg.transform.SetParent(root.transform, false); lg.transform.localPosition = new Vector3(0f, headY, 0.4f);
            w._eyes = lg.AddComponent<Light>(); w._eyes.type = LightType.Point; w._eyes.range = 4.5f; w._eyes.intensity = 3f; w._eyes.color = new Color(1f, 0.08f, 0.05f); w._eyes.shadows = LightShadows.None;
            // two burning red eyes you can see from across the camp: white-hot cores in a soft red glow
            for (int e = -1; e <= 1; e += 2) StoryFX.EyeGlow(root.transform, new Vector3(e * 0.085f, headY + 0.02f, 0.24f), 0.34f);
            w._rends = root.GetComponentsInChildren<Renderer>();
            var steps = StoryFX.Sfx("walker_steps");
            if (steps != null) { w._steps = StoryFX.Loop(root, steps, 0f, true); w._steps.minDistance = 3f; w._steps.maxDistance = 35f; w._steps.Pause(); }
            // smoke while it burns
            var ps = new GameObject("Smoke").AddComponent<ParticleSystem>(); ps.transform.SetParent(root.transform, false); ps.transform.localPosition = Vector3.up * 1.3f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 1.1f; main.startSpeed = 1.2f; main.startSize = 0.35f; main.startColor = new Color(1f, 0.45f, 0.15f, 0.8f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = -0.3f;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.5f, 2f, 0.4f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.6f, 0.2f), 0f), new GradientColorKey(new Color(0.1f, 0.1f, 0.1f), 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var mat = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop"); if (mat != null) ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play(); w._smoke = ps;
            w.Show(false);
            return w;
        }

        void Glow(Color c) { foreach (var m in _mats) if (m != null) m.SetColor("_EmissionColor", c); }

        void Show(bool on)
        {
            if (_rends != null) foreach (var r in _rends) if (r != null) r.enabled = on;
            if (_eyes != null) _eyes.enabled = on;
        }

        /// <summary>For the ending: just stand there, eyes burning, staring at something.</summary>
        public void Pose(Vector3 at, Vector3 lookAt)
        {
            if (_run != null) StopCoroutine(_run); _run = null; Active = false;
            if (_steps != null) _steps.Pause();
            transform.position = at;
            var d = lookAt - at; d.y = 0f; if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            Show(true);
            if (_eyes != null) { _eyes.intensity = 5f; _eyes.range = 6f; }
        }

        public void Vanish() { Show(false); }

        public void Hunt(Transform player, PlayerStats stats, PlayerEquipment eq)
        {
            _player = player; _stats = stats; _eq = eq;
            if (_run != null) StopCoroutine(_run);
            _run = StartCoroutine(Run());
        }

        public void Abort()
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
            if (Active) StartCoroutine(Flicker(false));
        }

        bool SpawnPoint(out Vector3 at)
        {
            var cam = Camera.main != null ? Camera.main.transform : _player;
            var back = -cam.forward; back.y = 0f; back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;
            for (int i = 0; i < 10; i++)
            {
                var p = _player.position + Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * back * Random.Range(15f, 21f);
                if (!Floor(p, out at)) continue;
                if (Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 2.2f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                return true;
            }
            at = Vector3.zero; return false;
        }

        static bool Floor(Vector3 p, out Vector3 g)
        {
            g = p;
            var t = Terrain.activeTerrain;
            if (t != null && t.terrainData != null)
            {
                var local = p - t.transform.position; var size = t.terrainData.size;
                if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z) { g = new Vector3(p.x, t.SampleHeight(p) + t.transform.position.y, p.z); return true; }
            }
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { g = h.point; return true; }
            return false;
        }

        bool InBeam(Vector3 chest)
        {
            if (_eq == null || !_eq.TorchOn) return false;
            if (TorchBattery.I != null && TorchBattery.I.charge <= 0f) return false;
            var l = _eq.TorchLight; if (l == null || !l.enabled) return false;
            var from = l.transform.position; var to = chest - from; float d = to.magnitude;
            float range = Mathf.Min(l.range > 0f ? l.range : 25f, 26f);
            if (d > range) return false;
            float half = l.type == LightType.Spot ? Mathf.Clamp(l.spotAngle * 0.5f, 12f, 30f) : 22f;
            if (Vector3.Angle(l.transform.forward, to) > half) return false;
            if (Physics.Raycast(from, to / d, out var hit, d - 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(_player)) return false;
            return true;
        }

        IEnumerator Run()
        {
            if (_player == null || !SpawnPoint(out var at)) { Finish(); yield break; }
            transform.position = at; Face();
            Active = true; _burn = 0f;
            yield return Flicker(true);
            var growl = StoryFX.Sfx("walker_growl"); if (growl != null) StoryFX.OneShotAt(growl, transform.position + Vector3.up * 2f, 1f);
            if (FirstSighting) { FirstSighting = false; StoryFX.Say("walker_camp"); StoryFX.Shake(0.15f, 0.8f); }
            if (_steps != null) { _steps.volume = 0f; _steps.UnPause(); if (!_steps.isPlaying) _steps.Play(); }

            float life = 0f, bob = 0f;
            while (true)
            {
                float dt = Time.deltaTime; life += dt;
                if (_stats == null || _stats.IsDead) { yield return Flicker(false); break; }
                var chest = transform.position + Vector3.up * 1.6f;
                bool lit = InBeam(chest);
                _burn = lit ? _burn + dt : Mathf.Max(0f, _burn - dt * 0.5f);
                float k = _burn / BurnNeeded;
                Glow(new Color(1f, 0.35f, 0.08f) * (k * k * 3f * (0.7f + Random.value * 0.6f)));
                var em = _smoke.emission; em.rateOverTime = lit ? 35f : 0f;
                if (_burn >= BurnNeeded) { yield return Burn(); break; }

                // stands for a moment when it appears, then charges
                var to = _player.position - transform.position; to.y = 0f; float dist = to.magnitude;
                float sp = life < 1.2f ? 0f : (lit ? speed * 0.2f : speed);
                if (dist > 0.01f) transform.position += to / dist * Mathf.Min(sp * dt, dist);
                bob += sp * dt;
                if (Floor(transform.position, out var g)) transform.position = g + Vector3.up * (Mathf.Abs(Mathf.Sin(bob * 1.6f)) * 0.06f);
                Face();
                if (_steps != null) _steps.volume = Mathf.MoveTowards(_steps.volume, sp > 0.5f ? 1f : 0f, dt * 4f);
                if (_eyes != null) _eyes.intensity = 3f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 2f;

                if (dist < 1.4f) { yield return Catch(); break; }
                if (life > 28f) { yield return Flicker(false); break; }
                yield return null;
            }
            Finish();
        }

        void Finish()
        {
            Active = false; _run = null;
            if (_steps != null) _steps.Pause();
            if (_smoke != null) { var em = _smoke.emission; em.rateOverTime = 0f; }
            Done?.Invoke();
        }

        IEnumerator Burn()
        {
            if (_steps != null) _steps.Pause();
            var shriek = StoryFX.Sfx("walker_shriek");
            if (shriek != null) { StoryFX.OneShotAt(shriek, transform.position + Vector3.up * 2f, 1f); StoryFX.Play2D(shriek, 0.45f); }
            _smoke.Emit(60);
            if (_eyes != null) { _eyes.color = new Color(1f, 0.55f, 0.2f); _eyes.range = 9f; _eyes.intensity = 8f; }
            // it goes up in flames...
            var blaze = StoryFX.Fire(transform.position, 0.9f, 2.5f, 0f);
            if (blaze != null) blaze.transform.SetParent(null, true);
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                transform.localScale = new Vector3(1f + Mathf.Sin(t * 40f) * 0.04f, 1f - t * 0.15f, 1f + Mathf.Sin(t * 37f) * 0.04f);
                Glow(new Color(1f, 0.45f, 0.1f) * (2f + t * 5f) * (0.7f + Random.value * 0.6f));
                yield return null;
            }
            // ...and bursts
            var gore = StoryFX.Sfx("walker_gore"); if (gore != null) StoryFX.OneShotAt(gore, transform.position + Vector3.up * 1.5f, 1f);
            Gore.Burst(transform.position + Vector3.up * 1.3f);
            StoryFX.Shake(0.25f, 0.4f);
            Show(false); transform.localScale = Vector3.one;
            if (_eyes != null) { _eyes.color = new Color(1f, 0.08f, 0.05f); _eyes.range = 4.5f; }
            Glow(Color.black);
            if (!_burnedOnce) { _burnedOnce = true; MadushaScreenFX.I.Message("It burned away in the light... it'll be back.", 3f); }
        }

        IEnumerator Catch()
        {
            if (_steps != null) _steps.Pause();
            var hit = StoryFX.Sfx("walker_hit");
            if (hit != null) AudioSource.PlayClipAtPoint(hit, Camera.main != null ? Camera.main.transform.position : transform.position, 1f);
            _hits++;
            bool fatal = Random.value < 0.25f;                             // 75% you tear free, 25% it's over
            float dmg = fatal ? _stats.Health + 1f : Mathf.Min(_stats.MaxHealth * 0.22f, Mathf.Max(1f, _stats.Health - 1f));
            _stats.TakeDamage(dmg);
            MadushaScreenFX.I.HurtFlash();
            StoryFX.Shake(0.6f, 0.6f);
            if (!fatal) MadushaScreenFX.I.Message(_hits == 1 ? "You tore free! Keep the torch on it!" : "You got away... barely. Next time it might not let go.", 2.5f);
            yield return Flicker(false);
        }

        IEnumerator Flicker(bool on)
        {
            for (int i = 0; i < 3; i++) { Show(!on); yield return new WaitForSeconds(0.05f); Show(on); yield return new WaitForSeconds(0.05f); }
            Show(on);
        }

        void Face() { if (_player == null) return; var d = _player.position - transform.position; d.y = 0f; if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d); }
    }

    /// <summary>Aviation lights for the rescue helicopter: red beacon, white tail strobe, nav lights, landing light.</summary>
    public class HeliLights : MonoBehaviour
    {
        Light _beacon, _strobe, _landing; Renderer _beaconBulb, _strobeBulb; Transform _host; Material _beaconOn, _beaconOff, _strobeOn, _strobeOff;
        public float landingBoost;
        public Light Landing => _landing;

        public static HeliLights Fit(GameObject heli)
        {
            var hl = heli.GetComponent<HeliLights>(); if (hl != null) return hl;
            hl = heli.AddComponent<HeliLights>(); hl.Build(); return hl;
        }

        void Build()
        {
            var t = transform;
            Bounds b = new Bounds(t.position, Vector3.one * 4f); bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            // the model's nose faces local -Z, so the tail is along +forward
            float tailLen = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(t.forward.x), Mathf.Abs(t.forward.y), Mathf.Abs(t.forward.z)));
            float halfW = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(t.right.x), Mathf.Abs(t.right.y), Mathf.Abs(t.right.z)));
            Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z), belly = new Vector3(b.center.x, b.min.y + 0.2f, b.center.z);
            Vector3 tail = b.center + t.forward * tailLen * 0.95f, nose = b.center - t.forward * tailLen * 0.7f;

            Vector3 left = b.center - t.right * halfW, right = b.center + t.right * halfW, lampAt = Vector3.Lerp(belly, nose, 0.5f);
            var rig = GetComponentInChildren<RescueHeli>(true); var host = t;                  // the realistic model knows where its lamps are
            if (rig != null)
            {
                host = rig.transform; Vector3 P(Vector3 v) => host.TransformPoint(v);
                top = P(RescueHeli.Beacon); tail = P(RescueHeli.Strobe); left = P(RescueHeli.NavLeft); right = P(RescueHeli.NavRight); lampAt = P(RescueHeli.Lamp);
            }
            _host = host;
            _beaconOn = StoryFX.Unlit(new Color(1f, 0.1f, 0.05f)); _beaconOff = StoryFX.Unlit(new Color(0.2f, 0.02f, 0.02f));
            _strobeOn = StoryFX.Unlit(Color.white); _strobeOff = StoryFX.Unlit(new Color(0.25f, 0.25f, 0.25f));
            _beacon = Lamp("Beacon", top, new Color(1f, 0.08f, 0.05f), 9f, 0f, out _beaconBulb, _beaconOff);
            _strobe = Lamp("TailStrobe", tail, Color.white, 14f, 0f, out _strobeBulb, _strobeOff);
            Lamp("NavRed", left, new Color(1f, 0.1f, 0.1f), 3f, 1.5f, out _, StoryFX.Unlit(new Color(1f, 0.1f, 0.1f)));
            Lamp("NavGreen", right, new Color(0.1f, 1f, 0.3f), 3f, 1.5f, out _, StoryFX.Unlit(new Color(0.1f, 1f, 0.3f)));
            var lg = new GameObject("LandingLight"); lg.transform.SetParent(host, false); lg.transform.position = lampAt;
            lg.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(Vector3.down, -t.forward, 0.35f).normalized, -t.forward);
            _landing = lg.AddComponent<Light>(); _landing.type = LightType.Spot; _landing.spotAngle = 55f; _landing.innerSpotAngle = 25f; _landing.range = 70f;
            _landing.intensity = 12f; _landing.color = new Color(1f, 0.96f, 0.88f); _landing.shadows = LightShadows.None;
        }

        Light Lamp(string name, Vector3 at, Color c, float range, float intensity, out Renderer bulb, Material m)
        {
            var g = new GameObject(name); g.transform.SetParent(_host, false); g.transform.position = at;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(g.transform, false); s.transform.localScale = Vector3.one * (_host != transform ? 0.12f : 0.22f);
            bulb = s.GetComponent<Renderer>(); if (m != null) bulb.sharedMaterial = m; bulb.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        void Update()
        {
            // red beacon: one flash a second; white strobe: double flash
            float b = Mathf.Repeat(Time.time, 1f);
            bool beacon = b < 0.12f;
            _beacon.intensity = beacon ? 9f : 0f; if (_beaconBulb != null) _beaconBulb.sharedMaterial = beacon ? _beaconOn : _beaconOff;
            float s = Mathf.Repeat(Time.time + 0.4f, 1.3f);
            bool strobe = s < 0.05f || (s > 0.16f && s < 0.21f);
            _strobe.intensity = strobe ? 30f : 0f; if (_strobeBulb != null) _strobeBulb.sharedMaterial = strobe ? _strobeOn : _strobeOff;
            _landing.intensity = Mathf.Lerp(12f, 45f, landingBoost);
        }
    }

    /// <summary>A gore burst when the Walker is burned: dark chunks and blood that fall and lie there for a while.</summary>
    static class Gore
    {
        static Material _flesh, _blood;
        public static void Burst(Vector3 at)
        {
            if (_flesh == null) _flesh = StoryFX.Lit(new Color(0.18f, 0.03f, 0.03f));
            if (_blood == null) _blood = StoryFX.Lit(new Color(0.35f, 0.0f, 0.0f));
            for (int i = 0; i < 22; i++)
            {
                var g = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
                g.name = "Gore"; g.layer = 2;
                g.transform.position = at + Random.insideUnitSphere * 0.4f;
                g.transform.rotation = Random.rotation;
                g.transform.localScale = Vector3.one * Random.Range(0.06f, 0.2f) * (i % 3 == 0 ? 0.7f : 1f);
                var r = g.GetComponent<Renderer>(); var m = i % 2 == 0 ? _flesh : _blood; if (m != null) r.sharedMaterial = m;
                var rb = g.AddComponent<Rigidbody>(); rb.mass = 0.2f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearVelocity = (Random.insideUnitSphere * 1.2f + Vector3.up * 0.9f) * Random.Range(3f, 6.5f);
                rb.angularVelocity = Random.insideUnitSphere * 10f;
                Object.Destroy(g, Random.Range(7f, 11f));
            }
            // a spray of blood and embers
            var ps = new GameObject("GoreSpray").AddComponent<ParticleSystem>(); ps.transform.position = at;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.duration = 0.4f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f); main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0f, 0f), new Color(1f, 0.45f, 0.1f));
            main.gravityModifier = 1.4f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 140) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
            var mat = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop"); if (mat != null) ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play(); Object.Destroy(ps.gameObject, 3f);
            var l = new GameObject("BurstLight").AddComponent<Light>(); l.transform.position = at; l.type = LightType.Point; l.color = new Color(1f, 0.45f, 0.15f); l.range = 10f; l.intensity = 8f; l.shadows = LightShadows.None;
            Object.Destroy(l.gameObject, 0.25f);
        }
    }

    /// <summary>More red eyes in the dark: pairs that open between the tents, blink, and close when the torch finds them.</summary>
    public class Watchers : MonoBehaviour
    {
        class Pair { public Transform t; public Light l; public Renderer[] r; public float open, life; }
        readonly List<Pair> _pairs = new(); Material _mat; Transform _player; PlayerEquipment _eq;

        public static Watchers Spawn(Transform parent, int n)
        {
            var w = new GameObject("WatcherEyes").AddComponent<Watchers>(); w.transform.SetParent(parent, false);
            w._mat = StoryFX.Unlit(new Color(1f, 0.08f, 0.04f) * 3f);
            for (int i = 0; i < n; i++) w._pairs.Add(w.MakePair());
            return w;
        }

        Pair MakePair()
        {
            var p = new Pair { t = new GameObject("Eyes").transform };
            p.t.SetParent(transform, false);
            var rs = new List<Renderer>();
            for (int e = -1; e <= 1; e += 2) { var r = StoryFX.EyeGlow(p.t, new Vector3(e * 0.09f, 0f, 0f), 0.32f); if (r != null) rs.Add(r); }
            p.r = rs.ToArray();
            p.l = p.t.gameObject.AddComponent<Light>(); p.l.type = LightType.Point; p.l.color = new Color(1f, 0.08f, 0.04f); p.l.range = 2f; p.l.intensity = 0f; p.l.shadows = LightShadows.None;
            p.life = Random.Range(0f, 6f); p.open = 0f;
            Hide(p);
            return p;
        }

        void Hide(Pair p) { foreach (var r in p.r) r.enabled = false; p.l.intensity = 0f; p.open = 0f; }

        void Place(Pair p)
        {
            if (_player == null) return;
            for (int i = 0; i < 8; i++)
            {
                var at = _player.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(14f, 26f);
                if (!StoryFX.Ground(at + Vector3.up * 4f, out var g, out _, 12f)) continue;
                p.t.position = g + Vector3.up * Random.Range(1.5f, 2.3f);
                var to = _player.position - p.t.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) p.t.rotation = Quaternion.LookRotation(to);
                p.life = Random.Range(3f, 8f); p.open = 0.001f;
                return;
            }
        }

        void Update()
        {
            if (_player == null) { var f = FindAnyObjectByType<FirstPersonController>(); if (f != null) _player = f.transform; _eq = FindAnyObjectByType<PlayerEquipment>(); return; }
            var torch = _eq != null && _eq.TorchOn ? _eq.TorchLight : null;
            foreach (var p in _pairs)
            {
                if (p.open <= 0f) { p.life -= Time.deltaTime; if (p.life <= 0f) Place(p); continue; }
                p.life -= Time.deltaTime;
                bool lit = torch != null && torch.enabled && Vector3.Angle(torch.transform.forward, p.t.position - torch.transform.position) < 22f
                           && (p.t.position - torch.transform.position).magnitude < 28f;
                if (lit || p.life <= 0f) { Hide(p); p.life = Random.Range(2f, 6f); continue; }
                p.open = Mathf.Min(1f, p.open + Time.deltaTime * 0.8f);
                bool blink = Mathf.Repeat(Time.time * 0.7f + p.t.position.x, 3f) < 0.12f;
                foreach (var r in p.r) r.enabled = !blink;
                p.l.intensity = blink ? 0f : 1.4f * p.open;
                var to = _player.position - p.t.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) p.t.rotation = Quaternion.LookRotation(to);
            }
        }
    }
}
