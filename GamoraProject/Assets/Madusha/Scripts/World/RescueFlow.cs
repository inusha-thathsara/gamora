using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Cutscenes;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// The last chapter at the Army Camp, around the team's HelicopterFinaleController (public API + events only):
    /// a heavy storm, three red flares to light on the helipad (the rescue starts after the third), a tree that
    /// comes down, a lightning strike that nearly hits you, the torch battery giving out, a lantern that moves by
    /// itself - then the team's helicopter landing / boarding - then OUR ending: the flight out at dawn, the last
    /// words, LAST SIGNAL and the credits, and back to the main menu.
    /// </summary>
    public class RescueFlow : MonoBehaviour
    {
        /// <summary>Credits - change the names here.</summary>
        public static string[] Credits =
        {
            "A GAMORA 2026 BUILDATHON GAME",
            "",
            "TEAM BACK TRACK",
            "Madusha",
            "Nadeesha",
            "Inusha",
            "Madhura",
            "",
            "University of Moratuwa",
            "",
            "Made with Unity 6",
            "Voices generated with ElevenLabs",
            "",
            "Menu music: \"Dark Times\" Kevin MacLeod (incompetech.com)",
            "Licensed under Creative Commons: By Attribution 4.0",
            "",
            "Ship: based on \"Sailing ship\" by cyc3w, modified",
            "<size=60%>sketchfab.com/3d-models/sailing-ship-8490acd37fe24074a827d7c5897a3871</size>",
            "Licensed under Creative Commons: By Attribution 4.0",
            "<size=60%>creativecommons.org/licenses/by/4.0</size>",
            "",
            "Rescue helicopter: based on \"Helicopter\" by mohamed ouartassi, modified",
            "<size=60%>sketchfab.com/3d-models/helicopter-1172f6d424964e6388068076738be429</size>",
            "Pilot: based on \"Mech Pilot UN.\" by gueriero, modified",
            "<size=60%>sketchfab.com/3d-models/mech-pilot-un-722b12227c634489a3436a18a07064d4</size>",
            "Licensed under Creative Commons: By Attribution 4.0",
            "",
            "Thank you for playing.",
        };

        public static bool Pending { get; private set; }
        public static int FlaresLit { get; private set; }
        public static readonly List<Transform> Flares = new();
        public static RescueFlow I { get; private set; }
        /// <summary>Seconds still to defend the pad, or -1 before the third flare and 0 during landing.</summary>
        public static float RemainingForSave => I == null || !I._rescueStarted ? -1f
            : CampNight.HoldOut ? CampNight.HoldLeft : I._pendingHold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Pending = false; FlaresLit = 0; Flares.Clear(); I = null; }

        /// <summary>Which flares burn, one bit per flare (for the save).</summary>
        public static int LitMask()
        {
            int m = 0;
            for (int i = 0; i < Flares.Count; i++) { var f = Flares[i] != null ? Flares[i].GetComponent<RescueFlare>() : null; if (f != null && f.Lit) m |= 1 << i; }
            return m;
        }

        /// <summary>Called when the Army Camp loads after the tower was activated (before the team's Start runs).</summary>
        public static void Begin(GameObject host)
        {
            if (!QuestState.TowerActivated || QuestState.Escaped) return;
            // Awake registers the charge owner before the resume coroutine restores the snapshot.
            if (TorchBattery.I == null) host.AddComponent<TorchBattery>();
            // TowerActivated stays TRUE (otherwise the team's north-trail gate sends you back up to the tower).
            // The team's finale is held back by pausing its component until the flares are lit.
            var fin = FindAnyObjectByType<HelicopterFinaleController>();
            if (fin != null) fin.enabled = false;
            foreach (var gate in FindObjectsByType<TowerEntranceGate>())
                foreach (var c in gate.GetComponentsInChildren<Collider>()) c.enabled = false;
            Pending = true; FlaresLit = 0; Flares.Clear();
            host.AddComponent<RescueFlow>();
        }

        HelicopterFinaleController _finale; FirstPersonController _fpc; MadushaScreenFX _fx;
        RescueHeli _rig;                                               // the realistic helicopter (null = the team's low-poly one is used)
        GameObject _heli; GameObject _figure; Vector3 _pad; bool _treeDone, _strikeDone, _lanternDone, _ended, _batteryLine;
        float _nextFlash; CampNight _night; AudioSource HoldMusic;
        const float HoldOutSeconds = 60f;
        bool _rescueStarted;
        // During the flare animation the HUD timer does not exist yet. Zero means landing.
        float _pendingHold = HoldOutSeconds;

        void Awake() { I = this; }

        /// <summary>Continue: the flares that were burning burn again (no sounds, no story beats replayed) and the
        /// helicopter countdown picks up with the time that was left, instead of starting over.</summary>
        public void Restore(int mask, float holdLeft)
        {
            for (int i = 0; i < Flares.Count; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                var f = Flares[i] != null ? Flares[i].GetComponent<RescueFlare>() : null;
                if (f != null && !f.Lit) f.LightQuiet();
            }
            int n = 0; foreach (var t in Flares) if (t != null && t.GetComponent<RescueFlare>().Lit) n++;
            FlaresLit = n;
            if (n >= 1) { _treeDone = true; _lanternDone = true; }       // those moments already happened
            if (n >= 2) _strikeDone = true;
            if (n >= 3 && !_rescueStarted)
            {
                _pendingHold = holdLeft < 0f ? HoldOutSeconds : Mathf.Min(holdLeft, HoldOutSeconds);
                BeginRescue();
            }
        }

        void BeginRescue()
        {
            if (_rescueStarted) return;
            _rescueStarted = true;
            StartCoroutine(HoldOutMusic());                           // the score starts the moment the third flare catches
            Fence(24f);                                               // from here on you stay by the helipad
            StartCoroutine(StartRescue());
        }

        IEnumerator Start()
        {
            _fx = MadushaScreenFX.I;
            bool resumed = ResumeState.Resuming;                       // Continue: keep the torch charge you saved
            _finale = FindAnyObjectByType<HelicopterFinaleController>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            if (_finale == null || _fpc == null) { Release(); yield break; }
            _heli = typeof(HelicopterFinaleController).GetField("helicopterRoot", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_finale) as GameObject;
            _rig = RescueHeli.Fit(_heli);
            var padT = typeof(HelicopterFinaleController).GetField("helipadTarget", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_finale) as Transform;
            _pad = padT != null ? padT.position : new Vector3(0f, 0.35f, 22f);
            _finale.OnBoarding += Boarding;
            _finale.OnEscaped += Escaped;
            _finale.OnExtractionFailed += Failed;

            // stand at the camp's north edge, facing the helipad (where the team's finale puts the player too)
            var cc = _fpc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            _fpc.transform.SetPositionAndRotation(new Vector3(0f, 1.15f, 41.5f), Quaternion.Euler(0f, 180f, 0f));
            if (cc != null) cc.enabled = true;

            // the storm
            var rain = new GameObject("RescueRain").AddComponent<JungleRain>();
            rain.forceIntensity = 0.95f; rain.announce = false; rain.dropMaterial = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop");
            CampAudioSynth.Instance?.SetStormActive(true, 0f);
            if (CinematicLook.I != null) CinematicLook.I.SetStorm(0.6f);
            PlaceFlares();
            while (!_fpc.enabled) yield return null;                 // after the arrival cutscene
            yield return new WaitForSeconds(1f);
            if (FlaresLit < 3) _fx.Message("They need to see the helipad - light the three flares!", 3.5f);
            if (!resumed && TorchBattery.I != null) TorchBattery.I.charge = Mathf.Min(TorchBattery.I.charge, 0.07f);   // ...and of course the torch is nearly dead
            _nextFlash = Time.time + 4f;
            _night = gameObject.AddComponent<CampNight>(); _night.Begin();      // the lights die, batteries, the Walker
        }

        void OnDestroy() { if (I == this) I = null; if (_finale != null) { _finale.OnBoarding -= Boarding; _finale.OnEscaped -= Escaped; _finale.OnExtractionFailed -= Failed; } }

        void Release() { Pending = false; QuestState.TowerActivated = true; if (_finale != null && !_finale.enabled) _finale.enabled = true; }

        void Update()
        {
            if (_ended || _fpc == null) return;
            if (Time.time > _nextFlash && (Pending || CampNight.HoldOut)) { _nextFlash = Time.time + Random.Range(9f, 17f); StartCoroutine(Lightning(false)); }
            if (Pending && FlaresLit >= 1 && !_treeDone) { _treeDone = true; StartCoroutine(GrassFire()); }
            if (Pending && FlaresLit >= 2 && !_strikeDone) { _strikeDone = true; StartCoroutine(Lightning(true)); }
            if (Pending && FlaresLit >= 1 && !_lanternDone) Lantern();
            var tb = TorchBattery.I;
            if (!_batteryLine && tb != null && tb.charge <= 0f) { _batteryLine = true; StoryFX.Say("battery_dies"); }
        }

        // ---------------- flares ----------------
        void PlaceFlares()
        {
            for (int i = 0; i < 3; i++)
            {
                float a = (i / 3f) * Mathf.PI * 2f + 0.5f;
                var p = _pad + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 7f;
                if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out var g, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) p = g.point;
                var go = new GameObject("RescueFlare_" + i); go.transform.position = p;
                go.AddComponent<RescueFlare>().flow = this;
                Flares.Add(go.transform);
            }
        }

        public void FlareLit()
        {
            FlaresLit++;
            if (FlaresLit < 3) { _fx.Message($"Flare lit ({FlaresLit}/3).", 2f); return; }
            _fx.Message("All three flares are burning. Listen... rotors!", 3f);
            BeginRescue();
        }

        /// <summary>An invisible ring around the helipad: the last stand happens here, not in the houses.</summary>
        void Fence(float radius)
        {
            var root = new GameObject("HelipadFence").transform; root.position = _pad;
            const int n = 32;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = _pad + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius; var p1 = _pad + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                var w = new GameObject("Fence"); w.transform.SetParent(root, true);
                w.transform.SetPositionAndRotation((p0 + p1) * 0.5f + Vector3.up * 3f, Quaternion.LookRotation(p1 - p0));
                var c = w.AddComponent<BoxCollider>(); c.size = new Vector3(0.4f, 14f, (p1 - p0).magnitude + 0.3f);
            }
            root.gameObject.AddComponent<FenceNag>().Setup(_pad, radius);
        }

        class FenceNag : MonoBehaviour
        {
            Vector3 _c; float _r, _next; Transform _p;
            public void Setup(Vector3 c, float r) { _c = c; _r = r; var f = FindAnyObjectByType<FirstPersonController>(); _p = f != null ? f.transform : null; }
            void Update()
            {
                if (_p == null || Time.time < _next) return;
                var fpc = _p.GetComponent<FirstPersonController>();
                if (fpc == null || !fpc.enabled || !_p.gameObject.activeInHierarchy) return;   // cutscene / boarding: stay quiet
                var d = _p.position - _c; d.y = 0f;
                if (d.magnitude > _r - 2f) { _next = Time.time + 6f; MadushaScreenFX.I.Message("Stay by the helipad - the helicopter is coming!", 2.5f); }
            }
        }

        IEnumerator StartRescue()
        {
            yield return new WaitForSeconds(1.5f);
            Pending = false;
            for (float w = 0; w < 15f && _night == null; w += Time.deltaTime) yield return null;   // Continue: wait for the night to set up
            float hold = _pendingHold;
            // 60 seconds (or what was left): the helicopter circles in out of the storm while the Walker comes at you more and more
            if (_night != null && hold > 0f) _night.StartHoldOut(hold);
            yield return HeliInbound(hold);
            _pendingHold = 0f;
            if (_night != null) _night.EndNight();
            if (_rig == null) _fx.Message("It's coming down - get to the helipad!", 3f);

            // wake the team's finale without its Start() teleporting the player (Start only does that while TowerActivated)
            QuestState.TowerActivated = false;
            _finale.enabled = true;
            yield return null; yield return null;
            QuestState.TowerActivated = true;
            QuestState.NotifyChanged();
            if (_rig != null) _rig.PrepareLanding(_finale);
            _finale.TriggerStormFinale();                              // the team's helicopter, countdown and boarding
            if (_rig != null) { _rig.PlayLanding(_finale, _fpc, _pad); StartCoroutine(BoardHint()); }
            if (_heli != null)                                         // a searchlight sweeping the camp
            {
                var lg = new GameObject("Searchlight"); var mount = _heli.transform;
                if (_rig != null) { mount = new GameObject("SearchlightMount").transform; mount.SetParent(_rig.transform, false); mount.SetLocalPositionAndRotation(new Vector3(0.35f, 0.5f, -2.5f), Quaternion.Euler(0f, 180f, 0f)); }   // under the nose, sweeping ahead
                lg.transform.SetParent(mount, false); lg.transform.localPosition = _rig != null ? Vector3.zero : new Vector3(0f, -0.6f, -2.5f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 28f; l.range = 70f; l.intensity = 40f; l.color = new Color(1f, 0.97f, 0.9f); l.shadows = LightShadows.None;
                lg.AddComponent<Sweep>(); if (_rig != null) _rig.AddBeam(l);
                var hl = _heli.GetComponent<HeliLights>();
                if (hl != null) StartCoroutine(LandingGlare(hl));
            }
        }

        IEnumerator BoardHint()
        {
            for (float t = 0; t < 30f && _finale != null && !_finale.HelicopterLanded && !(_rig != null && _rig.Touched); t += Time.deltaTime) yield return null;
            if (_finale != null && !_landed && !_ended) _fx.Message("They found you! Get in the helicopter!", 1.5f);       // gone again before the [E] prompt can show
        }

        /// <summary>The helicopter shows up far out over the camp, circles with its beacon and strobes, then lines up
        /// for the team's own descent (it ends exactly where that descent starts, so there's no jump).</summary>
        IEnumerator HeliInbound(float seconds)
        {
            if (_heli == null) { yield return new WaitForSeconds(seconds); yield break; }
            var F = BindingFlags.Instance | BindingFlags.NonPublic;
            var startT = typeof(HelicopterFinaleController).GetField("approachStart", F)?.GetValue(_finale) as Transform;
            var mainRotor = typeof(HelicopterFinaleController).GetField("mainRotorPivot", F)?.GetValue(_finale) as Transform;
            var tailRotor = typeof(HelicopterFinaleController).GetField("tailRotorPivot", F)?.GetValue(_finale) as Transform;
            Vector3 approach = startT != null ? startT.position : new Vector3(0f, 30f, 65f);
            Quaternion approachRot = Quaternion.Euler(6f, -15f, 0f);
            var h = _heli.transform;
            _heli.SetActive(true);
            var lights = HeliLights.Fit(_heli); if (_rig != null) _rig.AddBeam(lights.Landing);
            AudioSource rotor = null;
            var clip = StoryFX.Sfx("heli_rotor");
            if (clip != null) { rotor = StoryFX.Loop(_heli, clip, 0.9f, true); rotor.minDistance = 15f; rotor.maxDistance = 220f; rotor.dopplerLevel = 0.3f; }

            const float approachTime = 9f;
            float radius = 95f, height = _pad.y + 42f, ang = Random.Range(0f, Mathf.PI * 2f);
            bool said30 = seconds < 30f, said10 = seconds < 10f;
            Vector3 lastPos = h.position;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float left = seconds - t;
                if (!said30 && left < 30f) { said30 = true; _fx.Message("Rotors getting closer... hold on!", 2.5f); }
                if (!said10 && left < 10f) { said10 = true; _fx.Message("Ten more seconds... stay alive!", 2.5f); }
                // shrinking circle around the camp
                radius = Mathf.Lerp(95f, 55f, t / seconds);
                ang += Time.deltaTime * 0.16f;
                var circle = _pad + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radius; circle.y = height;
                var tangent = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                var circleRot = Quaternion.LookRotation(-tangent) * Quaternion.Euler(4f, 0f, -12f);   // nose = local -Z, banked into the turn
                if (left > approachTime) { h.position = circle; h.rotation = circleRot; }
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, 1f - left / approachTime);
                    h.position = Vector3.Lerp(circle, approach, u);
                    h.rotation = Quaternion.Slerp(circleRot, approachRot, u);
                }
                if (mainRotor != null) mainRotor.Rotate(0f, 920f * Time.deltaTime, 0f, Space.Self);
                if (tailRotor != null) tailRotor.Rotate(1450f * Time.deltaTime, 0f, 0f, Space.Self);
                lastPos = h.position;
                yield return null;
            }
            h.SetPositionAndRotation(approach, approachRot);
        }

        /// <summary>The last minute's score: Resources/MadushaSfx/holdout_music.mp3 (drop any mp3 there with that name to replace it).</summary>
        IEnumerator HoldOutMusic()
        {
            var clip = StoryFX.Sfx("holdout_music"); if (clip == null) yield break;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();       // normally preloaded on arrival (CampNight)
            for (float w = 0; w < 1f && clip.loadState == AudioDataLoadState.Loading; w += Time.unscaledDeltaTime) yield return null;
            AudioSource Src() { var x = gameObject.AddComponent<AudioSource>(); x.clip = clip; x.loop = false; x.spatialBlend = 0f; x.priority = 0; x.bypassReverbZones = true; return x; }
            var a = Src(); a.volume = 1f; a.Play();                       // full volume from the first beat
            HoldMusic = a;
            // keep it going until the helicopter is down: when the track runs out, cross-fade back into its build-up
            while (!_landed && !_ended)
            {
                if (a.isPlaying && a.clip.length - a.time < 4f)
                {
                    var b2 = Src(); b2.time = Mathf.Min(20f, clip.length * 0.33f); b2.volume = 0f; b2.Play();
                    for (float t = 0; t < 4f; t += Time.deltaTime) { b2.volume = t / 4f; if (a != null) a.volume = 1f - t / 4f; yield return null; }
                    if (a != null) Destroy(a);
                    a = b2; HoldMusic = a;
                }
                yield return null;
            }
            if (a == null) yield break;
            for (float t = 0; t < 3f && a != null; t += Time.deltaTime) { a.volume = Mathf.Lerp(1f, 0f, t / 3f); yield return null; }
            if (a != null) a.Stop();
        }
        bool _landed;

        IEnumerator LandingGlare(HeliLights hl)
        {
            for (float t = 0; t < 8f && hl != null; t += Time.deltaTime) { hl.landingBoost = Mathf.Clamp01(t / 5f); yield return null; }
        }

        class Sweep : MonoBehaviour
        {
            void Update() { transform.localRotation = Quaternion.Euler(55f + Mathf.Sin(Time.time * 0.7f) * 12f, Mathf.Sin(Time.time * 0.45f) * 35f, 0f); }
        }

        // ---------------- threats ----------------
        IEnumerator Lightning(bool near)
        {
            _fx.WhiteFlash(near ? 0.85f : 0.4f);
            var sun = RenderSettings.sun; float baseI = sun != null ? sun.intensity : 0f;
            if (sun != null) sun.intensity = baseI + (near ? 3f : 1.8f);
            Light strike = null;
            if (near)
            {
                var fwd = _fpc.transform.forward; fwd.y = 0f;
                var at = _fpc.transform.position + Quaternion.Euler(0f, 50f, 0f) * fwd.normalized * 8f + Vector3.up * 1f;
                strike = new GameObject("Strike").AddComponent<Light>(); strike.transform.position = at;
                strike.type = LightType.Point; strike.range = 25f; strike.intensity = 30f; strike.color = new Color(0.8f, 0.85f, 1f);
                AudioLibrary.Play2D("Storm/sfx_thunder_crack_01", 1f, 0.75f, 0.8f);
                AudioLibrary.Play2D("Tower/sfx_electric_spark", 1f, 0.5f, 0.6f);
                StoryFX.Shake(0.35f, 0.7f);
                var head = Camera.main != null ? Camera.main.transform.position : _fpc.transform.position;
                if (StoryFX.Exposed(head)) StoryFX.Hurt(8f);
                _fx.Message("That was close!", 2f);
            }
            yield return new WaitForSeconds(0.12f);
            if (sun != null) sun.intensity = baseI;
            if (strike != null) Destroy(strike.gameObject, 0.2f);
            if (!near)
            {
                yield return new WaitForSeconds(Random.Range(0.5f, 1.5f));
                CampAudioSynth.Instance?.PlayThunder();
            }
        }

        /// <summary>Lightning hits the ground between you and the next flare and sets the scrub on fire - go round it.</summary>
        IEnumerator GrassFire()
        {
            yield return new WaitForSeconds(2f);
            Transform next = null; foreach (var f in Flares) if (f != null && !f.GetComponent<RescueFlare>().Lit) { next = f; break; }
            var p = _fpc.transform.position;
            var dir = next != null ? next.position - p : _fpc.transform.forward; dir.y = 0f;
            float dist = dir.magnitude; dir = dist > 0.1f ? dir / dist : Vector3.forward;
            var spot = p + dir * Mathf.Clamp(dist * 0.5f, 4f, 8f);
            StoryFX.Ground(spot, out spot, out _);
            StoryFX.Bolt(spot);
            _fx.WhiteFlash(0.9f);
            AudioLibrary.Play2D("Storm/sfx_thunder_crack_01", 1f, 0.75f, 0.8f);
            AudioLibrary.Play2D("Tower/sfx_electric_spark", 0.9f, 0.6f, 0.7f);
            StoryFX.Shake(0.3f, 0.6f);
            var side = Vector3.Cross(Vector3.up, dir);
            for (int i = -1; i <= 1; i++)
            {
                StoryFX.Ground(spot + side * (i * 2.2f), out var at, out _);
                StoryFX.Fire(at, i == 0 ? 1.4f : 1.0f, 60f);
            }
            yield return new WaitForSeconds(0.6f);
            _fx.Message("The lightning set the ground on fire - go around it!", 3f);
        }

        void Lantern()
        {
            var dress = GameObject.Find("MadushaDressing");
            var tents = dress != null ? dress.transform.Find("Tents") : null;
            if (tents == null) { _lanternDone = true; return; }
            foreach (Transform tent in tents)
            {
                var lamp = tent.Find("LampLight");
                if (lamp == null || (lamp.position - _fpc.transform.position).sqrMagnitude > 7f * 7f) continue;
                _lanternDone = true;
                StartCoroutine(SwingLamp(lamp));
                return;
            }
        }

        IEnumerator SwingLamp(Transform lamp)
        {
            var l = lamp.GetComponent<Light>(); var p0 = lamp.position; float i0 = l != null ? l.intensity : 1f;
            StoryFX.OneShotAt(StoryFX.Static(), p0, 0.5f);
            yield return new WaitForSeconds(0.5f);
            StoryFX.Say("radio_whisper_2");
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                lamp.position = p0 + new Vector3(Mathf.Sin(t * 3.2f) * 0.35f * (1f - t / 4f), 0f, 0f);
                if (l != null) l.intensity = Random.value < 0.15f ? 0f : i0 * (0.6f + 0.4f * Mathf.Sin(t * 20f));
                yield return null;
            }
            lamp.position = p0; if (l != null) l.intensity = 0f;           // ...and it goes out
        }

        // ---------------- boarding, failure ----------------
        void Boarding()
        {
            _landed = true;
            if (_rig != null) _rig.PlayBoarding(_fpc);
            var fence = GameObject.Find("HelipadFence"); if (fence != null) Destroy(fence);   // on board: no more "stay by the helipad"
            var at = _pad + new Vector3(9f, 0f, -6f);
            if (Physics.Raycast(at + Vector3.up * 10f, Vector3.down, out var g, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) at = g.point;
            _figure = StoryFX.Figure(at, _pad + Vector3.up * 8f);
        }

        void Failed() { StoryFX.Say("turning_back"); }

        // ============================== THE ENDING ==============================
        void Escaped() { if (!_ended) { _ended = true; StartCoroutine(Ending()); } }

        IEnumerator Ending()
        {
            var hidden = StoryFX.HideTeamCanvases();
            _fx.Letterbox(true, 1f);
            var playerCam = Camera.main;
            var cam = StoryFX.CineCam("EndingCamera"); var ct = cam.transform;
            if (playerCam != null) { ct.SetPositionAndRotation(playerCam.transform.position, playerCam.transform.rotation); playerCam.enabled = false; }
            cam.tag = "MainCamera";
            if (_rig != null) _rig.EndFilm(false);                                        // the cabin camera is done, this one takes over
            if (_figure != null) Destroy(_figure);
            var heli = _heli != null ? _heli.transform : null;
            Vector3 heading = heli != null ? -heli.forward : Vector3.forward; heading.y = 0f; heading = heading.sqrMagnitude > 0.1f ? heading.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, heading);
            Vector3 hp = heli != null ? heli.position : ct.position;
            StartCoroutine(EndingMusic());

            // ---- 1) SLOW-MOTION LIFT-OFF, seen from the mud of the helipad ----
            var low = _pad - heading * 13f + side * 7f; if (StoryFX.Ground(low + Vector3.up * 5f, out var lg, out _, 15f)) low = lg; low += Vector3.up * 0.7f;
            ct.position = low; ct.rotation = Quaternion.LookRotation(hp - low);
            float slow = 0.38f;
            for (float t = 0; t < 4.2f; t += Time.unscaledDeltaTime)
            {
                Time.timeScale = Mathf.Lerp(Time.timeScale, slow, Time.unscaledDeltaTime * 3f);
                if (heli != null) { heli.position += (Vector3.up * 4f + heading * 1.2f) * Time.deltaTime; hp = heli.position; }
                ct.position = low + Random.insideUnitSphere * 0.03f;                       // rotor wash
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(hp - ct.position), Time.unscaledDeltaTime * 2.5f);
                yield return null;
            }
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime) { Time.timeScale = Mathf.Lerp(slow, 1f, t / 0.6f); yield return null; }
            Time.timeScale = 1f;

            // ---- 2) LOOKING DOWN FROM THE DOOR: it's standing on the helipad. And it isn't alone. ----
            CampWalker stalker = CampWalker.Make();
            var stand = _pad + heading * 3f; if (StoryFX.Ground(stand + Vector3.up * 5f, out var sg, out _, 15f)) stand = sg;
            stalker.Pose(stand, hp);
            var eyes = new List<GameObject>();
            for (int i = 0; i < 9; i++)
            {
                var at = _pad + Quaternion.Euler(0f, i * 40f + Random.Range(-12f, 12f), 0f) * Vector3.forward * Random.Range(9f, 22f);
                if (!StoryFX.Ground(at + Vector3.up * 5f, out var eg, out _, 15f)) continue;
                eyes.Add(EyePair(eg + Vector3.up * Random.Range(1.5f, 2.3f), hp));
            }
            foreach (var e in eyes) e.SetActive(false);
            var growl = StoryFX.Sfx("walker_growl"); if (growl != null) StoryFX.Play2D(growl, 0.7f);
            var door = hp + Vector3.down * 1.2f + side * 1.4f;
            for (float t = 0; t < 5f; t += Time.deltaTime)
            {
                if (heli != null) { heli.position += (Vector3.up * 2.2f + heading * 2f) * Time.deltaTime; hp = heli.position; }
                door = hp + Vector3.down * 1.2f + side * 1.4f;
                var target = stand + Vector3.up * 2f;
                ct.position = Vector3.Lerp(door, Vector3.Lerp(door, target, 0.12f), t / 5f);
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(target - ct.position), Time.deltaTime * 3f);
                cam.fieldOfView = Mathf.Lerp(55f, 32f, t / 5f);                           // slow zoom onto its eyes
                int open = Mathf.FloorToInt(t / 4f * eyes.Count);
                for (int i = 0; i < eyes.Count; i++) if (i < open && !eyes[i].activeSelf) eyes[i].SetActive(true);
                yield return null;
            }
            _fx.WhiteFlash(0.7f); CampAudioSynth.Instance?.PlayThunder();
            stalker.Vanish(); foreach (var e in eyes) Destroy(e);
            yield return new WaitForSeconds(0.6f);
            cam.fieldOfView = 55f;

            // ---- 2b) ALONGSIDE THE COCKPIT: the pilot takes you out through the storm (only with the realistic helicopter) ----
            if (_rig != null && heli != null)
            {
                StoryFX.Say("pilot_end");
                heli.position += Vector3.up * 34f + heading * 12f;                               // (a cut: by now it has climbed clear of the hills)
                // inside the storm clouds: thick fog and a plain dark sky, lit up once by lightning
                var fogC = RenderSettings.fogColor; float fogD = RenderSettings.fogDensity; var sky = cam.clearFlags; var skyC = cam.backgroundColor; var cloud = new Color(0.10f, 0.13f, 0.18f);
                RenderSettings.fogColor = cloud; RenderSettings.fogDensity = 0.03f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = cloud; float far = cam.farClipPlane; cam.farClipPlane = 55f;
                for (float t = 0; t < 5f; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / 5f);
                    heli.position += (heading * Mathf.Lerp(6f, 13f, k) + Vector3.up * 2f) * Time.deltaTime; hp = heli.position;
                    ct.position = heli.TransformPoint(Vector3.Lerp(new Vector3(-3.1f, 2.5f, -5.6f), new Vector3(-7.5f, 3.4f, -4.2f), k)) + Random.insideUnitSphere * 0.012f;
                    ct.rotation = Quaternion.LookRotation(heli.TransformPoint(Vector3.Lerp(new Vector3(-0.4f, 2.0f, -1.6f), new Vector3(0f, 2f, 0.8f), k)) - ct.position);
                    cam.fieldOfView = Mathf.Lerp(33f, 50f, k);
                    if (t > 2.3f && t - Time.deltaTime <= 2.3f) { _fx.WhiteFlash(0.22f); CampAudioSynth.Instance?.PlayThunder(); }
                    float bolt = Mathf.Max(0f, 1f - Mathf.Abs(t - 2.42f) * 5f);
                    cam.backgroundColor = RenderSettings.fogColor = Color.Lerp(cloud, new Color(0.30f, 0.36f, 0.46f), bolt);
                    _rig.KeyLight(heli.TransformPoint(new Vector3(-6f, 6f, -7f)), new Color(0.72f, 0.83f, 1f), 130f + bolt * 110f);  // moonlight on the red paint
                    yield return null;
                }
                RenderSettings.fogColor = fogC; RenderSettings.fogDensity = fogD; cam.clearFlags = sky; cam.backgroundColor = skyC; cam.farClipPlane = far;
                cam.fieldOfView = 55f;
            }

            // ---- 3) THE PULL-BACK: up and away over the whole island, toward the moon ----
            var sunL = RenderSettings.sun;
            if (sunL != null) sunL.transform.rotation = Quaternion.LookRotation(-(heading * Mathf.Cos(11f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(11f * Mathf.Deg2Rad)));
            var rays = SunRays.Attach(cam); rays.moon = true;
            StartCoroutine(RaysIn(rays, 2f, 8f));
            StartCoroutine(Moonrise(10f, cam));
            StartCoroutine(Titles());
            if (_rig == null) StoryFX.Say("pilot_end");
            float speed = 8f;
            var from = hp - heading * 18f + side * 10f + Vector3.up * 3f;
            var to = _pad - heading * 150f + side * 40f + Vector3.up * 120f;               // high above and behind the island
            for (float t = 0; t < 14f; t += Time.deltaTime)
            {
                speed = Mathf.MoveTowards(speed, 22f, Time.deltaTime * 3f);
                if (heli != null) { heli.position += (heading * speed + Vector3.up * 1.6f) * Time.deltaTime; hp = heli.position; }
                float k = Mathf.SmoothStep(0f, 1f, t / 14f);
                ct.position = Vector3.Lerp(from, to, k);
                var look = Vector3.Lerp(hp, hp + heading * 60f, k * 0.5f);
                if (_rig != null && t < 6f) _rig.KeyLight(hp - heading * 6f + side * 7f + Vector3.up * 8f, new Color(0.7f, 0.82f, 1f), 170f);
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(look - ct.position), Time.deltaTime * 2f);
                if (t > 7f && t - Time.deltaTime <= 7f) StoryFX.Say("you_end");
                yield return null;
            }
            // ---- 4) the last shot holds: the tiny lights of the helicopter crossing the moon. Credits roll over it. ----
            var still = ct.position;
            StartCoroutine(HoldShot(heli, ct, still, heading));
            if (rays != null) rays.strength = 1f;
            yield return new WaitForSeconds(1.5f);
            StoryFX.Say("made_it");                                     // half laughing, half crying
            yield return new WaitForSeconds(7f);
            yield return Credits_();
            // ---- 5) black. static. a voice. ----
            yield return _fx.FadeTo(1f, 2f, Color.black);
            yield return PostCredits();
            Time.timeScale = 1f;
            GameSave.Clear();
            MadushaWorldFlow.ForgetVisited();
            QuestState.ResetAll();
            SceneManager.LoadScene("MainMenu");
            StoryFX.Show(hidden);
        }

        IEnumerator HoldShot(Transform heli, Transform ct, Vector3 still, Vector3 heading)
        {
            while (!_creditsDone)
            {
                if (heli != null) heli.position += (heading * 22f + Vector3.up * 1.2f) * Time.deltaTime;
                ct.position = still;
                if (heli != null) ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(heli.position - ct.position), Time.deltaTime * 0.6f);
                yield return null;
            }
        }
        bool _creditsDone;

        static GameObject EyePair(Vector3 at, Vector3 lookAt)
        {
            var g = new GameObject("EndEyes"); g.transform.position = at;
            var d = lookAt - at; if (d.sqrMagnitude > 0.01f) g.transform.rotation = Quaternion.LookRotation(d);
            for (int e = -1; e <= 1; e += 2) StoryFX.EyeGlow(g.transform, new Vector3(e * 0.1f, 0f, 0f), 0.4f);
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.08f, 0.04f); l.range = 3f; l.intensity = 2.5f; l.shadows = LightShadows.None;
            return g;
        }

        /// <summary>The hold-out score fades as you lift off; the ending theme carries the flight out and the credits.</summary>
        IEnumerator EndingMusic()
        {
            if (HoldMusic != null) StartCoroutine(FadeOut(HoldMusic, 2.5f));
            var clip = StoryFX.Sfx("ending_music"); if (clip == null) yield break;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var a = gameObject.AddComponent<AudioSource>(); a.clip = clip; a.spatialBlend = 0f; a.priority = 0; a.volume = 0f; a.ignoreListenerPause = true;
            a.Play();
            for (float t = 0; t < 3f; t += Time.unscaledDeltaTime) { a.volume = Mathf.Lerp(0f, 0.9f, t / 3f); yield return null; }
            _endMusic = a;
        }
        AudioSource _endMusic;

        static IEnumerator FadeOut(AudioSource a, float s)
        {
            float v0 = a.volume;
            for (float t = 0; t < s && a != null; t += Time.unscaledDeltaTime) { a.volume = Mathf.Lerp(v0, 0f, t / s); yield return null; }
            if (a != null) a.Stop();
        }

        /// <summary>After the credits: radio static, a voice, and a pair of eyes opening in the black.</summary>
        IEnumerator PostCredits()
        {
            if (_endMusic != null) yield return FadeOut(_endMusic, 2f);
            yield return new WaitForSeconds(2f);
            var canvas = MadushaUI.MakeCanvas(transform, "PostCredits", 640); var root = canvas.transform;
            var bg = new GameObject("Black", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(root, false);
            MadushaUI.Rect(bg, Vector2.zero, Vector2.one); bg.GetComponent<Image>().color = Color.black;
            var hiss = StoryFX.Loop(gameObject, StoryFX.Buzz(), 0f);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { hiss.volume = Mathf.Lerp(0f, 0.18f, t / 1.5f); yield return null; }
            StoryFX.Say("radio_post");
            var line = MadushaUI.Text(root, new Vector2(0.1f, 0.12f), new Vector2(0.9f, 0.2f), 26, new Color(0.7f, 0.75f, 0.7f), FontStyles.Italic, shadow: false);
            line.alignment = TextAlignmentOptions.Center;
            const string msg = "...is anyone... still there?";
            for (int i = 0; i <= msg.Length; i++)
            {
                line.text = msg.Substring(0, i); line.alpha = Random.value < 0.15f ? 0.4f : 1f;
                yield return new WaitForSeconds(msg[Mathf.Max(0, i - 1)] == '.' ? 0.12f : 0.06f);
            }
            yield return new WaitForSeconds(1.6f);
            // the eyes: they open slowly in the black, glowing, blink once... and close
            var eyeRoot = new GameObject("Eyes", typeof(RectTransform)); eyeRoot.transform.SetParent(root, false);
            MadushaUI.Rect(eyeRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var parts = new List<(RawImage img, float a)>(); var lids = new List<RectTransform>();
            foreach (var sx in new[] { -1f, 1f })
            {
                var eye = new GameObject("Eye", typeof(RectTransform)); eye.transform.SetParent(eyeRoot.transform, false);
                var er = eye.GetComponent<RectTransform>(); er.anchoredPosition = new Vector2(sx * 95f, 30f); er.localRotation = Quaternion.Euler(0f, 0f, sx * -8f);
                (float size, Color c)[] layers = { (520f, new Color(0.6f, 0f, 0f, 0.25f)), (230f, new Color(1f, 0.08f, 0.02f, 0.55f)), (95f, new Color(1f, 0.35f, 0.15f, 0.9f)), (34f, new Color(1f, 0.85f, 0.75f, 1f)) };
                foreach (var (size, c) in layers)
                {
                    var g = new GameObject("Glow", typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(eye.transform, false);
                    var ri = g.GetComponent<RawImage>(); ri.texture = SunRays.GlowTexture(); ri.raycastTarget = false; ri.color = new Color(c.r, c.g, c.b, 0f);
                    ri.rectTransform.sizeDelta = new Vector2(size * 1.25f, size * 0.6f);             // an almond, not a circle
                    parts.Add((ri, c.a));
                }
                lids.Add(er);
            }
            void Eyes(float open, float glow)
            {
                foreach (var l in lids) l.localScale = new Vector3(1f, Mathf.Max(0.02f, open), 1f);
                foreach (var (img, a) in parts) { var c = img.color; c.a = a * glow; img.color = c; }
            }
            Eyes(0f, 0f);
            var growlEnd = StoryFX.Sfx("walker_growl");
            for (float t = 0; t < 2.2f; t += Time.deltaTime)                              // slowly open
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 2.2f);
                Eyes(k, k * (0.85f + Mathf.PerlinNoise(t * 7f, 0f) * 0.3f));
                hiss.volume = Mathf.Lerp(0.18f, 0.04f, k);
                if (t > 1f && t - Time.deltaTime <= 1f && growlEnd != null) StoryFX.Play2D(growlEnd, 0.55f);
                yield return null;
            }
            for (float t = 0; t < 1.6f; t += Time.deltaTime) { Eyes(1f, 0.9f + Mathf.PerlinNoise(t * 6f, 3f) * 0.25f); yield return null; }   // staring
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { Eyes(1f - t / 0.25f, 1f); yield return null; }                           // blink
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { Eyes(t / 0.25f, 1.15f); yield return null; }
            for (float t = 0; t < 1.4f; t += Time.deltaTime) { Eyes(1f, 1.15f + Mathf.Sin(t * 9f) * 0.08f); yield return null; }
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { float k = 1f - t / 0.6f; Eyes(k, k); yield return null; }                // gone
            Destroy(eyeRoot); line.alpha = 0f; hiss.Stop();
            AudioLibrary.Play2D("Storm/sfx_thunder_crack_01", 0.6f, 0.6f, 0.6f);
            yield return new WaitForSeconds(1.8f);
        }

        static IEnumerator RaysIn(SunRays rays, float delay, float seconds)
        {
            yield return new WaitForSeconds(delay);
            for (float t = 0; t < seconds && rays != null; t += Time.deltaTime) { rays.strength = Mathf.SmoothStep(0f, 1f, t / seconds); yield return null; }
        }

        /// <summary>The storm passes over: rain stops, clouds thin, cold moonlight over the sea. Still night.</summary>
        IEnumerator Moonrise(float seconds, Camera cam = null)
        {
            // a real night: dark sky with stars, not the daytime skybox
            var night = new Color(0.012f, 0.018f, 0.04f);
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = night; Stars(cam.transform); }
            var rain = FindObjectsByType<JungleRain>();
            var sun = RenderSettings.sun;
            float sunI0 = sun != null ? sun.intensity : 1f; Color sunC0 = sun != null ? sun.color : Color.white;
            Color fog0 = RenderSettings.fogColor; float den0 = RenderSettings.fogDensity; Color amb0 = RenderSettings.ambientLight;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            CampAudioSynth.Instance?.SetStormActive(false, 0f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                foreach (var r in rain) if (r != null) r.forceIntensity = Mathf.Lerp(0.95f, 0f, k);
                if (sun != null) { sun.intensity = Mathf.Lerp(sunI0, 0.32f, k); sun.color = Color.Lerp(sunC0, new Color(0.55f, 0.66f, 1f), k); }
                RenderSettings.fogColor = Color.Lerp(fog0, new Color(0.015f, 0.022f, 0.045f), k);
                RenderSettings.fogDensity = Mathf.Lerp(den0, 0.0045f, k);
                RenderSettings.ambientLight = Color.Lerp(amb0, new Color(0.035f, 0.045f, 0.085f), k);
                if (CinematicLook.I != null) CinematicLook.I.SetStorm(Mathf.Lerp(0.6f, 0.15f, k));
                yield return null;
            }
        }

        /// <summary>A field of stars far around the camera (it follows the camera's position, so they stay "at infinity").</summary>
        static void Stars(Transform camT)
        {
            var go = new GameObject("NightStars"); var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.maxParticles = 900; main.startLifetime = 9999f; main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop"); if (mat != null) r.sharedMaterial = mat;
            var arr = new ParticleSystem.Particle[900];
            for (int i = 0; i < arr.Length; i++)
            {
                var d = Random.onUnitSphere; if (d.y < 0.02f) d.y = Mathf.Abs(d.y) + 0.02f;     // only above the horizon
                arr[i].position = d.normalized * 900f;
                arr[i].startSize = Random.Range(0.8f, 2.6f) * (Random.value < 0.06f ? 2f : 1f);
                float b = Random.Range(0.55f, 1f); arr[i].startColor = new Color(b * 0.9f, b * 0.95f, b, 1f);
                arr[i].remainingLifetime = 9999f; arr[i].startLifetime = 9999f;
            }
            ps.Play();
            ps.SetParticles(arr, arr.Length);
            go.AddComponent<FollowPos>().target = camT;
        }

        class FollowPos : MonoBehaviour
        {
            public Transform target;
            void LateUpdate() { if (target != null) transform.position = target.position; }
        }

        /// <summary>Film-style title cards over the flight out.</summary>
        IEnumerator Titles()
        {
            var canvas = MadushaUI.MakeCanvas(transform, "EndTitles", 590); var root = canvas.transform;
            TextMeshProUGUI Line(float y0, float y1, float size, FontStyles style, Color c, float spacing)
            {
                var tx = MadushaUI.Text(root, new Vector2(0.07f, y0), new Vector2(0.93f, y1), size, c, style);
                tx.alignment = TextAlignmentOptions.Center; tx.characterSpacing = spacing; tx.alpha = 0f; return tx;
            }
            IEnumerator Card(TextMeshProUGUI[] lines, float hold, float spread)
            {
                var sp0 = new float[lines.Length]; for (int i = 0; i < lines.Length; i++) sp0[i] = lines[i].characterSpacing;
                float total = 1f + hold + 1f;
                for (float t = 0; t < total; t += Time.deltaTime)
                {
                    float a = t < 1f ? t : t > 1f + hold ? 1f - (t - 1f - hold) : 1f;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        float stagger = Mathf.Clamp01(a * 1.3f - i * 0.15f);
                        lines[i].alpha = Mathf.SmoothStep(0f, 1f, stagger);
                        lines[i].characterSpacing = sp0[i] + spread * (t / total);           // slow tracking-out, like a film title
                        lines[i].rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-14f, 10f, t / total));   // and a slow drift up
                        lines[i].transform.localScale = Vector3.one * Mathf.Lerp(0.97f, 1.02f, t / total);
                    }
                    yield return null;
                }
                foreach (var l in lines) Destroy(l.gameObject);
            }
            var gold = MadushaUI.Gold; var cream = MadushaUI.Cream; var muted = MadushaUI.Muted;
            yield return new WaitForSeconds(2.5f);
            yield return Card(new[] { Line(0.6f, 0.65f, 22, FontStyles.Normal, muted, 18f), Line(0.5f, 0.6f, 58, FontStyles.Bold, cream, 22f) }
                .Also(l => { l[0].text = "GAMORA  2026"; l[1].text = "TEAM BACK TRACK"; }), 2.0f, 8f);
            yield return new WaitForSeconds(0.3f);
            yield return Card(new[] { Line(0.58f, 0.63f, 20, FontStyles.Normal, muted, 14f), Line(0.48f, 0.57f, 40, FontStyles.Bold, cream, 16f) }
                .Also(l => { l[0].text = "A GAME BY"; l[1].text = "MADUSHA   \u00B7   NADEESHA   \u00B7   INUSHA   \u00B7   MADHURA"; }), 2.4f, 6f);
            yield return new WaitForSeconds(0.3f);
            yield return Card(new[] { Line(0.5f, 0.58f, 34, FontStyles.Normal, cream, 14f) }
                .Also(l => { l[0].text = "UNIVERSITY OF MORATUWA"; }), 1.8f, 6f);
            yield return new WaitForSeconds(0.3f);
            yield return Card(new[] { Line(0.47f, 0.55f, 34, FontStyles.Italic, cream, 8f) }
                .Also(l => { l[0].text = "the only way out was up."; }), 2.6f, 6f);
            Destroy(canvas.gameObject);
        }

        IEnumerator Credits_()
        {
            var canvas = MadushaUI.MakeCanvas(transform, "Credits", 600); var root = canvas.transform;
            // a soft dark band so the text reads over the moonlit sea
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(Image)); shade.transform.SetParent(root, false);
            MadushaUI.Rect(shade, Vector2.zero, Vector2.one); var shi = shade.GetComponent<Image>(); shi.color = new Color(0f, 0f, 0f, 0f);
            var title = MadushaUI.Text(root, new Vector2(0f, 0.5f), new Vector2(1f, 0.64f), 92, MadushaUI.Gold, FontStyles.Bold);
            title.characterSpacing = 28f; title.text = "LAST SIGNAL"; title.alpha = 0f;
            var sub = MadushaUI.Text(root, new Vector2(0f, 0.44f), new Vector2(1f, 0.5f), 24, MadushaUI.Cream, FontStyles.Italic);
            sub.text = "Rescued  \u2014  Night 3, 02:47"; sub.alpha = 0f;
            for (float t = 0; t < 2.5f; t += Time.deltaTime) { float k = t / 2.5f; title.alpha = k; title.characterSpacing = 28f + k * 10f; shi.color = new Color(0f, 0f, 0f, k * 0.45f); yield return null; }
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { sub.alpha = t / 1.5f; yield return null; }
            yield return Wait(3.5f);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { title.alpha = sub.alpha = 1f - t / 1.5f; yield return null; }
            // rolling credits over the shot
            var roll = MadushaUI.Text(root, new Vector2(0.2f, -1f), new Vector2(0.8f, 0f), 30, MadushaUI.Cream, FontStyles.Normal);
            roll.text = string.Join("\n", Credits); roll.lineSpacing = 34f;
            var rr = roll.rectTransform;
            for (float t = 0; t < 20f; t += Time.deltaTime)
            {
                var kb = Keyboard.current; if (kb != null && (kb.spaceKey.isPressed || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) && t > 1.5f) break;
                float y = Mathf.Lerp(-1f, 1.15f, t / 20f);
                rr.anchorMin = new Vector2(0.2f, y); rr.anchorMax = new Vector2(0.8f, y + 1f);
                yield return null;
            }
            _creditsDone = true;
            Destroy(canvas.gameObject);
        }

        static IEnumerator Wait(float s)
        {
            for (float t = 0; t < s; t += Time.deltaTime)
            {
                var kb = Keyboard.current; if (kb != null && kb.spaceKey.isPressed && t > 1f) yield break;
                yield return null;
            }
        }
    }

    /// <summary>A rescue flare on the helipad: [E] lights it - red light, sparks, hiss, warmth.</summary>
    public class RescueFlare : MonoBehaviour, IInteractable
    {
        public RescueFlow flow;
        public bool Lit { get; private set; }
        public string PromptText => Lit ? string.Empty : "Light the flare";
        Light _light; bool _glowOnStart;

        void Start()
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder); body.name = "Stick";
            body.transform.SetParent(transform, false); body.transform.localPosition = new Vector3(0f, 0.2f, 0f); body.transform.localScale = new Vector3(0.12f, 0.2f, 0.12f);
            var m = StoryFX.Lit(new Color(0.75f, 0.1f, 0.06f)); if (m != null) body.GetComponent<Renderer>().sharedMaterial = m;
            var col = body.GetComponent<CapsuleCollider>(); if (col != null) { col.radius = 4f; col.height = 8f; }   // easy to aim at
            var lg = new GameObject("Glow"); lg.transform.SetParent(transform, false); lg.transform.localPosition = Vector3.up * 0.8f;
            _light = lg.AddComponent<Light>(); _light.type = LightType.Point; _light.color = new Color(1f, 0.25f, 0.15f); _light.range = 2.5f; _light.intensity = 0.6f; _light.shadows = LightShadows.None;
            if (_glowOnStart) Burn(false);
        }

        /// <summary>Continue: burning again as it was, without counting it, the spark sound or the story beats.</summary>
        public void LightQuiet()
        {
            if (Lit) return;
            Lit = true;
            if (_light != null) Burn(false); else _glowOnStart = true;
        }

        void Update()
        {
            if (!Lit || _light == null) return;
            _light.intensity = 5f + Mathf.PerlinNoise(Time.time * 9f, transform.position.x) * 3f;
        }

        public void Interact(GameObject interactor)
        {
            if (Lit) return;
            Lit = true;
            Burn(true);
            if (flow != null) flow.FlareLit();
        }

        void Burn(bool spark)
        {
            if (_light != null) { _light.range = 16f; _light.intensity = 6f; }
            StoryFX.Loop(gameObject, StoryFX.Hiss("FlareHiss"), 0.45f, true);
            if (spark) AudioLibrary.Play2D("Tower/sfx_electric_spark", 0.5f, 1.4f, 1.5f);
            var ps = new GameObject("Sparks").AddComponent<ParticleSystem>(); ps.transform.SetParent(transform, false); ps.transform.localPosition = Vector3.up * 0.45f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 0.9f; main.startSpeed = 2.2f; main.startSize = 0.07f; main.startColor = new Color(1f, 0.4f, 0.2f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.6f;
            var em = ps.emission; em.rateOverTime = 40f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 0.05f;
            var mat = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop"); if (mat != null) ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ps.Play();
        }
    }

    static class ArrayAlso
    {
        public static T[] Also<T>(this T[] a, System.Action<T[]> f) { f(a); return a; }
    }
}
