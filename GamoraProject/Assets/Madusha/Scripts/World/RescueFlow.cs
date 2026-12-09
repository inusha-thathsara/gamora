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
            "Thank you for playing.",
        };

        public static bool Pending { get; private set; }
        public static int FlaresLit { get; private set; }
        public static readonly List<Transform> Flares = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Pending = false; FlaresLit = 0; Flares.Clear(); }

        /// <summary>Called when the Army Camp loads after the tower was activated (before the team's Start runs).</summary>
        public static void Begin(GameObject host)
        {
            if (!QuestState.TowerActivated || QuestState.Escaped) return;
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
        GameObject _heli; GameObject _figure; Vector3 _pad; bool _treeDone, _strikeDone, _lanternDone, _ended, _batteryLine;
        float _nextFlash; CampNight _night;
        const float HoldOutSeconds = 60f;

        IEnumerator Start()
        {
            _fx = MadushaScreenFX.I;
            _finale = FindAnyObjectByType<HelicopterFinaleController>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            if (_finale == null || _fpc == null) { Release(); yield break; }
            _heli = typeof(HelicopterFinaleController).GetField("helicopterRoot", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_finale) as GameObject;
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
            _fx.Message("They need to see the helipad - light the three flares!", 3.5f);
            if (TorchBattery.I != null) TorchBattery.I.charge = Mathf.Min(TorchBattery.I.charge, 0.07f);   // ...and of course the torch is nearly dead
            _nextFlash = Time.time + 4f;
            _night = gameObject.AddComponent<CampNight>(); _night.Begin();      // the lights die, batteries, the Walker
        }

        void OnDestroy() { if (_finale != null) { _finale.OnBoarding -= Boarding; _finale.OnEscaped -= Escaped; _finale.OnExtractionFailed -= Failed; } }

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
            StartCoroutine(StartRescue());
        }

        IEnumerator StartRescue()
        {
            yield return new WaitForSeconds(1.5f);
            Pending = false;
            // 60 seconds: the helicopter circles in out of the storm while the Walker comes at you more and more
            if (_night != null) _night.StartHoldOut(HoldOutSeconds);
            StartCoroutine(HoldOutMusic());
            yield return HeliInbound(HoldOutSeconds);
            if (_night != null) _night.EndNight();
            _fx.Message("It's coming down - get to the helipad!", 3f);

            // wake the team's finale without its Start() teleporting the player (Start only does that while TowerActivated)
            QuestState.TowerActivated = false;
            _finale.enabled = true;
            yield return null; yield return null;
            QuestState.TowerActivated = true;
            QuestState.NotifyChanged();
            _finale.TriggerStormFinale();                              // the team's helicopter, countdown and boarding
            if (_heli != null)                                         // a searchlight sweeping the camp
            {
                var lg = new GameObject("Searchlight"); lg.transform.SetParent(_heli.transform, false);
                lg.transform.localPosition = new Vector3(0f, -0.6f, -2.5f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 28f; l.range = 70f; l.intensity = 40f; l.color = new Color(1f, 0.97f, 0.9f); l.shadows = LightShadows.None;
                lg.AddComponent<Sweep>();
                var hl = _heli.GetComponent<HeliLights>();
                if (hl != null) StartCoroutine(LandingGlare(hl));
            }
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
            HeliLights.Fit(_heli);
            AudioSource rotor = null;
            var clip = StoryFX.Sfx("heli_rotor");
            if (clip != null) { rotor = StoryFX.Loop(_heli, clip, 0.9f, true); rotor.minDistance = 15f; rotor.maxDistance = 220f; rotor.dopplerLevel = 0.3f; }

            const float approachTime = 9f;
            float radius = 95f, height = _pad.y + 42f, ang = Random.Range(0f, Mathf.PI * 2f);
            bool said30 = false, said10 = false;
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
            clip.LoadAudioData();
            var a = gameObject.AddComponent<AudioSource>(); a.clip = clip; a.loop = false; a.spatialBlend = 0f; a.priority = 0; a.volume = 0f;
            a.bypassReverbZones = true; a.ignoreListenerPause = false;
            // start it so the end of the track lands when the helicopter touches down
            float lead = Mathf.Max(0f, clip.length - (HoldOutSeconds + 8f));
            a.time = Mathf.Min(lead, Mathf.Max(0f, clip.length - 1f));
            a.Play();
            for (float t = 0; t < 4f; t += Time.deltaTime) { a.volume = Mathf.Lerp(0f, 0.9f, t / 4f); yield return null; }
            while (a != null && a.isPlaying && !_ended) yield return null;
            if (a == null) yield break;
            for (float t = 0; t < 3f && a.isPlaying; t += Time.deltaTime) { a.volume = Mathf.Lerp(0.9f, 0f, t / 3f); yield return null; }
            a.Stop();
        }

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
            var heli = _heli != null ? _heli.transform : null;
            Vector3 heading = heli != null ? -heli.forward : Vector3.forward; heading.y = 0f; heading = heading.sqrMagnitude > 0.1f ? heading.normalized : Vector3.forward;
            Vector3 hp = heli != null ? heli.position : ct.position;

            // 1) a last look down at the helipad: the figure is standing there, looking up
            if (_figure != null)
            {
                var down = hp + Vector3.down * 2f;
                for (float t = 0; t < 3.2f; t += Time.deltaTime)
                {
                    ct.position = Vector3.Lerp(ct.position, down, Time.deltaTime * 2f);
                    ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(_figure.transform.position + Vector3.up * 1.5f - ct.position), Time.deltaTime * 2.5f);
                    if (heli != null) heli.position += (heading * 6f + Vector3.up * 3f) * Time.deltaTime;
                    yield return null;
                }
                _fx.WhiteFlash(0.6f); CampAudioSynth.Instance?.PlayThunder();
                Destroy(_figure);
                yield return new WaitForSeconds(0.8f);
            }

            // 2) out over the sea, the storm breaking up - the full moon comes out right ahead of the helicopter
            var sunL = RenderSettings.sun;
            if (sunL != null) sunL.transform.rotation = Quaternion.LookRotation(-(heading * Mathf.Cos(11f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(11f * Mathf.Deg2Rad)));
            var rays = SunRays.Attach(cam); rays.moon = true;
            StartCoroutine(RaysIn(rays, 2.5f, 7f));
            StartCoroutine(Moonrise(9f));
            StartCoroutine(Titles());
            StoryFX.Say("pilot_end");
            float speed = 0f;
            for (float t = 0; t < 11f; t += Time.deltaTime)
            {
                speed = Mathf.MoveTowards(speed, 26f, Time.deltaTime * 6f);
                if (heli != null) { heli.position += (heading * speed + Vector3.up * 2.5f) * Time.deltaTime; hp = heli.position; }
                var side = Vector3.Cross(Vector3.up, heading);
                var want = hp + side * 18f - heading * 14f + Vector3.up * 4f;
                ct.position = Vector3.Lerp(ct.position, want, Time.deltaTime * 1.5f);
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(hp - ct.position), Time.deltaTime * 2f);
                if (t > 6f && t - Time.deltaTime <= 6f) StoryFX.Say("you_end");
                yield return null;
            }
            // 3) the helicopter flies on toward the moon - moonbeams through the breaking clouds
            var still = ct.position;
            for (float t = 0; t < 9f; t += Time.deltaTime)
            {
                if (heli != null) { heli.position += (heading * speed + Vector3.up * 1.5f) * Time.deltaTime; hp = heli.position; }
                ct.position = still; ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(hp - ct.position), Time.deltaTime * 2f);
                if (t > 2.5f && t - Time.deltaTime <= 2.5f) GameSave.CaptureNow();      // the dawn becomes the menu background
                yield return null;
            }
            if (rays != null) rays.strength = 1f;
            // 4) fade to white, LAST SIGNAL, credits
            yield return _fx.FadeTo(1f, 2.2f, Color.white);
            yield return Credits_();
            GameSave.Clear();
            MadushaWorldFlow.ForgetVisited();
            QuestState.ResetAll();
            SceneManager.LoadScene("MainMenu");
            StoryFX.Show(hidden);
        }

        static IEnumerator RaysIn(SunRays rays, float delay, float seconds)
        {
            yield return new WaitForSeconds(delay);
            for (float t = 0; t < seconds && rays != null; t += Time.deltaTime) { rays.strength = Mathf.SmoothStep(0f, 1f, t / seconds); yield return null; }
        }

        /// <summary>The storm passes over: rain stops, clouds thin, cold moonlight over the sea. Still night.</summary>
        IEnumerator Moonrise(float seconds)
        {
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
                if (sun != null) { sun.intensity = Mathf.Lerp(sunI0, 0.55f, k); sun.color = Color.Lerp(sunC0, new Color(0.62f, 0.72f, 1f), k); }
                RenderSettings.fogColor = Color.Lerp(fog0, new Color(0.05f, 0.07f, 0.12f), k);
                RenderSettings.fogDensity = Mathf.Lerp(den0, 0.004f, k);
                RenderSettings.ambientLight = Color.Lerp(amb0, new Color(0.09f, 0.11f, 0.18f), k);
                if (CinematicLook.I != null) CinematicLook.I.SetStorm(Mathf.Lerp(0.6f, 0.15f, k));
                yield return null;
            }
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
                    }
                    yield return null;
                }
                foreach (var l in lines) Destroy(l.gameObject);
            }
            var gold = MadushaUI.Gold; var cream = MadushaUI.Cream; var muted = MadushaUI.Muted;
            yield return new WaitForSeconds(1.5f);
            yield return Card(new[] { Line(0.6f, 0.65f, 22, FontStyles.Normal, muted, 18f), Line(0.5f, 0.6f, 58, FontStyles.Bold, cream, 22f) }
                .Also(l => { l[0].text = "GAMORA  2026"; l[1].text = "TEAM BACK TRACK"; }), 2.0f, 8f);
            yield return new WaitForSeconds(0.3f);
            yield return Card(new[] { Line(0.58f, 0.63f, 20, FontStyles.Normal, muted, 14f), Line(0.48f, 0.57f, 40, FontStyles.Bold, cream, 16f) }
                .Also(l => { l[0].text = "A GAME BY"; l[1].text = "MADUSHA   \u00B7   NADEESHA   \u00B7   INUSHA   \u00B7   MADHURA"; }), 2.4f, 6f);
            yield return new WaitForSeconds(0.3f);
            yield return Card(new[] { Line(0.5f, 0.58f, 34, FontStyles.Normal, cream, 14f) }
                .Also(l => { l[0].text = "UNIVERSITY OF MORATUWA"; }), 1.8f, 6f);
            yield return new WaitForSeconds(0.3f);
            yield return Card(new[] { Line(0.5f, 0.64f, 84, FontStyles.Bold, gold, 30f), Line(0.43f, 0.49f, 26, FontStyles.Italic, cream, 6f) }
                .Also(l => { l[0].text = "LAST SIGNAL"; l[1].text = "the only way out"; }), 2.6f, 10f);
            Destroy(canvas.gameObject);
        }

        IEnumerator Credits_()
        {
            var canvas = MadushaUI.MakeCanvas(transform, "Credits", 600); var root = canvas.transform;
            var bg = new GameObject("White", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(root, false);
            MadushaUI.Rect(bg, Vector2.zero, Vector2.one); var bgi = bg.GetComponent<Image>(); bgi.color = Color.white;
            var title = MadushaUI.Text(root, new Vector2(0f, 0.5f), new Vector2(1f, 0.66f), 96, new Color(0.08f, 0.08f, 0.1f), FontStyles.Bold, shadow: false);
            title.characterSpacing = 24f; title.text = "LAST SIGNAL"; title.alpha = 0f;
            var sub = MadushaUI.Text(root, new Vector2(0f, 0.43f), new Vector2(1f, 0.5f), 26, new Color(0.3f, 0.25f, 0.2f), FontStyles.Italic, shadow: false);
            sub.text = "Rescued  -  Night 3, 02:47"; sub.alpha = 0f;
            var ocean = AudioLibrary.Load("Ambient/amb_ocean_waves");
            AudioSource src = null; if (ocean != null) { src = gameObject.AddComponent<AudioSource>(); src.clip = ocean; src.loop = true; src.volume = 0.4f; src.Play(); }
            for (float t = 0; t < 2f; t += Time.deltaTime) { title.alpha = t / 2f; yield return null; }
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { sub.alpha = t / 1.5f; yield return null; }
            yield return Wait(4f);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { title.alpha = 1f - t / 1.5f; sub.alpha = title.alpha; bgi.color = Color.Lerp(Color.white, Color.black, t / 1.5f); yield return null; }
            // rolling credits
            var roll = MadushaUI.Text(root, new Vector2(0.15f, -1f), new Vector2(0.85f, 0f), 30, MadushaUI.Cream, FontStyles.Normal, shadow: false);
            roll.text = string.Join("\n", Credits); roll.lineSpacing = 30f;
            var rr = roll.rectTransform;
            for (float t = 0; t < 14f; t += Time.deltaTime)
            {
                var kb = Keyboard.current; if (kb != null && (kb.spaceKey.isPressed || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) && t > 1.5f) break;
                float y = Mathf.Lerp(-1f, 1.1f, t / 14f);
                rr.anchorMin = new Vector2(0.15f, y); rr.anchorMax = new Vector2(0.85f, y + 1f);
                if (src != null) src.volume = Mathf.Lerp(0.4f, 0.15f, t / 14f);
                yield return null;
            }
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
        Light _light;

        void Start()
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder); body.name = "Stick";
            body.transform.SetParent(transform, false); body.transform.localPosition = new Vector3(0f, 0.2f, 0f); body.transform.localScale = new Vector3(0.12f, 0.2f, 0.12f);
            var m = StoryFX.Lit(new Color(0.75f, 0.1f, 0.06f)); if (m != null) body.GetComponent<Renderer>().sharedMaterial = m;
            var col = body.GetComponent<CapsuleCollider>(); if (col != null) { col.radius = 4f; col.height = 8f; }   // easy to aim at
            var lg = new GameObject("Glow"); lg.transform.SetParent(transform, false); lg.transform.localPosition = Vector3.up * 0.8f;
            _light = lg.AddComponent<Light>(); _light.type = LightType.Point; _light.color = new Color(1f, 0.25f, 0.15f); _light.range = 2.5f; _light.intensity = 0.6f; _light.shadows = LightShadows.None;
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
            _light.range = 16f; _light.intensity = 6f;
            StoryFX.Loop(gameObject, StoryFX.Hiss("FlareHiss"), 0.45f, true);
            AudioLibrary.Play2D("Tower/sfx_electric_spark", 0.5f, 1.4f, 1.5f);
            var ps = new GameObject("Sparks").AddComponent<ParticleSystem>(); ps.transform.SetParent(transform, false); ps.transform.localPosition = Vector3.up * 0.45f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 0.9f; main.startSpeed = 2.2f; main.startSize = 0.07f; main.startColor = new Color(1f, 0.4f, 0.2f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.6f;
            var em = ps.emission; em.rateOverTime = 40f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 0.05f;
            var mat = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop"); if (mat != null) ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ps.Play();
            if (flow != null) flow.FlareLit();
        }
    }

    static class ArrayAlso
    {
        public static T[] Also<T>(this T[] a, System.Action<T[]> f) { f(a); return a; }
    }
}
