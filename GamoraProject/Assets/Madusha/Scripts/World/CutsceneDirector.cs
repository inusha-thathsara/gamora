using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Keeps the story connected between scenes. When a scene starts:
    ///  - Beach (first time): PROLOGUE - storm at night, mayday on the radio, the ship is thrown onto the rocks and breaks up.
    ///  - coming from another scene: the JOURNEY MAP shows the route to the new place.
    ///  - first visit: an ESTABLISHING SHOT - the camera flies in over the area and down into the player's eyes, with a voice line.
    ///  - Jungle (first time): a monkey watches you from the path, screeches and runs off into the trees.
    ///  - then the wake-up (only at the start, on the Beach) or the walk-in.
    /// The HUD is hidden while it plays. Hold [Space] to skip.
    /// </summary>
    public class CutsceneDirector : MonoBehaviour
    {
        FirstPersonController _fpc; SceneLookProfile _p; string _scene, _prev; bool _first;
        readonly List<Canvas> _hidden = new();
        readonly List<System.Action> _cleanup = new();
        Camera _playerCam; Camera _cineCam; bool _skip; float _skipHeld; TextMeshProUGUI _skipHint;
        readonly List<MonoBehaviour> _paused = new(); float _startedAt; bool _rescued;

        public void Begin(FirstPersonController fpc, SceneLookProfile p, string scene, string prev, bool firstVisit)
        {
            _fpc = fpc; _p = p; _scene = scene; _prev = prev; _first = firstVisit;
            _fpc.enabled = false;
            Time.timeScale = 1f;
            // the team's pause / backpack overlay is switched off while the cutscene plays (its canvas is hidden,
            // so pressing Esc or Tab would otherwise pause the game invisibly and freeze the intro)
            foreach (var mb in FindObjectsByType<MonoBehaviour>())
                if (mb.enabled && mb.GetType().FullName == "Gamora.UI.GameFlowOverlay") { mb.enabled = false; _paused.Add(mb); }
            _startedAt = Time.unscaledTime;
            var fx = MadushaScreenFX.I;
            fx.StartCoroutine(fx.FadeTo(1f, 0f));
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return null;                                   // let every Start() run (HUD, inventory restore...)
            var fx = MadushaScreenFX.I;
            _fpc.enabled = false;
            HideHud(true);
            fx.Letterbox(true, 0.01f);
            _playerCam = Camera.main != null && Camera.main.transform.IsChildOf(_fpc.transform) ? Camera.main : _fpc.GetComponentInChildren<Camera>();
            _skipHint = MadushaUI.Text(MadushaUI.MakeCanvas(transform, "SkipHint", 535).transform, new Vector2(0.75f, 0.015f), new Vector2(0.99f, 0.06f), 18, MadushaUI.Muted, FontStyles.Normal, TextAlignmentOptions.Right);
            _skipHint.text = MadushaUI.Keys("Hold [Space] to skip");

            bool beachStart = _scene == "Beach" && _first;
            if (beachStart) yield return Part(Prologue());
            else if (JourneyMap.Knows(_prev) && _prev != _scene) yield return Part(JourneyMap.Play(_prev, _scene, transform));

            if (_first && !beachStart && !_skip) yield return Part(EstablishingShot());
            if (_first && _scene == "Jungle" && !_skip) yield return Part(MonkeyReveal());
            else if (!_first && _scene == "ArmyCamp") Say(CampArrivalLine());

            Cleanup();
            Destroy(_skipHint.canvas.gameObject);

            // hand over to the wake-up / walk-in, keep the HUD hidden until the player has control
            if (_p != null && _p.arrival == ArrivalStyle.Awaken && _first)
                gameObject.AddComponent<AwakenIntro>().Begin(_fpc, _p);          // (it takes over the black screen itself)
            else if (_p != null && _p.arrival != ArrivalStyle.None) gameObject.AddComponent<ArrivalIntro>().Begin(_fpc, _p);
            else { _fpc.enabled = true; yield return fx.FadeTo(0f, 1f); fx.Letterbox(false, 1f); }
            yield return new WaitForSeconds(0.2f);
            while (!_fpc.enabled) yield return null;
            Finish();
        }

        void Finish()
        {
            HideHud(false);
            foreach (var mb in _paused) if (mb != null) mb.enabled = true;
            _paused.Clear();
            Destroy(this);
        }

        /// <summary>Safety net: if anything ever goes wrong, the player gets control back instead of being stuck.</summary>
        void Rescue()
        {
            if (_rescued) return;
            _rescued = true;
            Debug.LogWarning("[Madusha] Cutscene took too long - giving control back to the player.");
            StopAllCoroutines();
            Cleanup();
            foreach (var a in GetComponents<AwakenIntro>()) a.ForceFinish();
            foreach (var a in GetComponents<ArrivalIntro>()) Destroy(a);
            var fx = MadushaScreenFX.I; fx.StartCoroutine(fx.FadeTo(0f, 0.5f)); fx.Letterbox(false, 0.5f);
            if (CinematicLook.I != null) { CinematicLook.I.SetFocusBlur(0f); CinematicLook.I.SetVintage(0f); CinematicLook.I.SetStorm(0f); }
            if (_skipHint != null) Destroy(_skipHint.canvas.gameObject);
            Time.timeScale = 1f;
            _fpc.enabled = true;
            Finish();
        }

        void Update()
        {
            if (Time.unscaledTime - _startedAt > 75f && !_fpc.enabled) { Rescue(); return; }
            var kb = Keyboard.current;
            if (kb == null || _skip) return;
            _skipHeld = kb.spaceKey.isPressed ? _skipHeld + Time.unscaledDeltaTime : 0f;
            if (_skipHint != null) _skipHint.alpha = 0.55f + 0.45f * Mathf.Clamp01(_skipHeld / 0.7f);
            if (_skipHeld > 0.7f) { _skip = true; MadushaVoice.I.StopAll(); }
        }

        // runs a part until it ends or the player skips
        IEnumerator Part(IEnumerator inner)
        {
            if (_skip) yield break;
            bool done = false; float started = Time.unscaledTime;
            var co = StartCoroutine(Wrap(inner, () => done = true));
            while (!done && !_skip && Time.unscaledTime - started < 30f) yield return null;   // a part never runs longer than 30 s (or if it breaks)
            if (!done) StopCoroutine(co);
            Cleanup();
            if (_skip) yield return MadushaScreenFX.I.FadeTo(1f, 0.3f);
        }

        // runs a part; if it throws, the error is logged and the cutscene simply moves on (never freezes)
        static IEnumerator Wrap(IEnumerator inner, System.Action onDone)
        {
            while (true)
            {
                object cur;
                try { if (!inner.MoveNext()) break; cur = inner.Current; }
                catch (System.Exception e) { Debug.LogException(e); break; }
                yield return cur;
            }
            onDone();
        }

        void Cleanup()
        {
            foreach (var a in _cleanup) { try { a(); } catch { /* already gone */ } }
            _cleanup.Clear();
            if (_cineCam != null) { _cineCam.tag = "Untagged"; Destroy(_cineCam.gameObject); }
            _cineCam = null;                                    // (Destroy only happens at the end of the frame - never reuse it)
            if (_playerCam != null) _playerCam.enabled = true;
            foreach (Transform t in transform) if (t.name == "JourneyMap") Destroy(t.gameObject);
        }

        static string CampArrivalLine() => QuestState.TowerActivated ? "return_ArmyCamp" : "arrive_ArmyCamp";

        void Say(string key) { var l = StoryLines.Get(key); MadushaVoice.I.SayNow(key, l.speaker, l.text); }

        void HideHud(bool hide)
        {
            if (hide)
            {
                foreach (var c in FindObjectsByType<Canvas>())
                    if (c.isRootCanvas && c.enabled && c.GetComponent<MadushaCanvasTag>() == null) { c.enabled = false; _hidden.Add(c); }
            }
            else { foreach (var c in _hidden) if (c != null) c.enabled = true; _hidden.Clear(); }
        }

        Camera CineCam()
        {
            if (_cineCam != null) return _cineCam;
            var go = new GameObject("CutsceneCamera") { tag = "MainCamera" };
            _cineCam = go.AddComponent<Camera>();
            if (_playerCam != null) { _cineCam.CopyFrom(_playerCam); _cineCam.depth = _playerCam.depth + 10f; _playerCam.enabled = false; }
            _cineCam.fieldOfView = 55f; _cineCam.nearClipPlane = 0.1f; _cineCam.farClipPlane = 600f;
            var data = _cineCam.GetUniversalAdditionalCameraData(); if (data != null) { data.renderPostProcessing = true; data.stopNaN = true; }
            return _cineCam;
        }

        // ================= establishing shot =================
        IEnumerator EstablishingShot()
        {
            if (_playerCam == null) yield break;
            var eye = _playerCam.transform;
            var target = eye.position;
            var fwd = eye.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            // find a high spot with a clear view of the player
            Vector3 start = target + (-fwd * 40f + Vector3.up * 26f), mid = target + (-fwd * 13f + Vector3.up * 7f);
            foreach (var ang in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 180f })
            {
                var dir = Quaternion.Euler(0f, ang, 0f) * -fwd;
                var s = target + dir * 40f + Vector3.up * 26f;
                if (Physics.Raycast(s + Vector3.up * 200f, Vector3.down, out var g, 400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) s.y = Mathf.Max(s.y, g.point.y + 14f);
                if (Physics.Linecast(s, target + Vector3.up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                start = s; mid = target + dir * 13f + Vector3.up * 7f;
                if (Physics.Raycast(mid + Vector3.up * 50f, Vector3.down, out var g2, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) mid.y = Mathf.Max(mid.y, g2.point.y + 3f);
                break;
            }
            var cam = CineCam(); var ct = cam.transform;
            var lookAt = target + Vector3.down * 0.5f;
            ct.SetPositionAndRotation(start, Quaternion.LookRotation(lookAt - start));
            string key = _scene == "ArmyCamp" ? CampArrivalLine() : "arrive_" + _scene;
            float secs = Mathf.Max(7f, StoryLines.Has(key) ? MadushaVoice.Duration(key, StoryLines.Get(key).text) + 1.5f : 7f);
            var fx = MadushaScreenFX.I;
            StartCoroutine(fx.FadeTo(0f, 1.2f));
            if (StoryLines.Has(key)) Say(key);
            for (float t = 0; t < secs; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / secs);
                var a = Vector3.Lerp(start, mid, k); var b = Vector3.Lerp(mid, target, k);
                ct.position = Vector3.Lerp(a, b, k);                                       // smooth curve down into the player's eyes
                var look = Quaternion.LookRotation((lookAt + Vector3.up * 0.5f * k) - ct.position + eye.forward * 0.001f);
                ct.rotation = Quaternion.Slerp(look, eye.rotation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, k)));
                if (t > secs - 0.8f && fx != null) fx.StartCoroutine(fx.FadeTo(1f, 0.7f));
                if (t > secs - 0.8f) { yield return new WaitForSeconds(0.8f); break; }
                yield return null;
            }
        }

        // ================= beach prologue: the shipwreck =================
        IEnumerator Prologue()
        {
            var fx = MadushaScreenFX.I;
            var rain = Loop("Ambient/amb_storm_rain_heavy", 0.85f);
            var waves = Loop("Ambient/amb_ocean_waves", 1f);
            var wind = gameObject.AddComponent<AudioSource>(); wind.clip = WindClip(); wind.loop = true; wind.volume = 0.6f; wind.Play();
            _cleanup.Add(() => { if (rain) Destroy(rain); if (waves) Destroy(waves); if (wind) Destroy(wind); });
            var look = CinematicLook.I;
            if (look != null) { look.SetStorm(1f); _cleanup.Add(() => { if (CinematicLook.I) CinematicLook.I.SetStorm(0f); }); }

            // where the open sea is: look around the spawn for the direction with the closest, longest stretch of water
            var spawn = _playerCam != null ? _playerCam.transform.position : _fpc.transform.position;
            float waterY = spawn.y - 3f;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name.IndexOf("Ocean", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) { waterY = r.bounds.max.y; break; }
            Vector3 seaDir = -_fpc.transform.forward; float shore = 30f, bestScore = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                var dir = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                float firstWater = -1f, run = 0f;
                for (float d = 5f; d <= 160f; d += 5f)
                {
                    bool water = IsWater(spawn + dir * d, waterY);
                    if (water) { if (firstWater < 0f) firstWater = d; run += 5f; }
                    else if (firstWater >= 0f) break;                      // land again (a bay / another island)
                }
                if (firstWater < 0f) continue;
                float score = run * 2f - firstWater;
                if (score > bestScore) { bestScore = score; seaDir = dir; shore = firstWater; }
            }
            seaDir.y = 0f; seaDir.Normalize();
            var side = Vector3.Cross(Vector3.up, seaDir);
            var toShore = -seaDir;
            var shipStart = spawn + seaDir * (shore + 75f); shipStart.y = waterY;
            var rocksAt = spawn + seaDir * (shore + 38f); rocksAt.y = waterY;

            if (StormPrologue.Ready)
            {
                // the realistic version: a ship that really floats on the storm waves (StormPrologue.cs)
                var film = StormPrologue.Play(transform, CineCam(), rocksAt, toShore, fx, a => _cleanup.Add(a), () => Say("prologue_radio"), Thunder);
                while (film.MoveNext()) yield return film.Current;
                if (rain) rain.volume = 0.2f; if (wind) wind.volume = 0.15f;
                for (float t = 0; t < 2f; t += Time.deltaTime) { if (waves) waves.volume = Mathf.Lerp(1f, 0.35f, t / 2f); yield return null; }
                yield break;
            }

            GameObject ship = Spawn("Prologue_Ship"), rocks = Spawn("Prologue_Rocks");
            if (rocks != null) rocks.transform.SetPositionAndRotation(rocksAt + Vector3.down * 1.5f, Quaternion.LookRotation(side));
            var rainFx = gameObject.AddComponent<JungleRain>();
            rainFx.forceIntensity = 1f; rainFx.announce = false; rainFx.dropMaterial = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop");
            _cleanup.Add(() => { if (rainFx) Destroy(rainFx); foreach (Transform t in transform) if (t.name == "RainDrops" || t.name == "LightningFlash") Destroy(t.gameObject); });

            // night storm: dark sky, thick sea fog (also hides the far side of the island)
            var cam = CineCam(); var ct = cam.transform; cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.035f, 0.045f, 0.06f);
            bool fog = RenderSettings.fog; var fogMode = RenderSettings.fogMode; var fogCol = RenderSettings.fogColor; float fogDen = RenderSettings.fogDensity;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = cam.backgroundColor; RenderSettings.fogDensity = 0.014f;
            _cleanup.Add(() => { RenderSettings.fog = fog; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogCol; RenderSettings.fogDensity = fogDen; });
            var sun = RenderSettings.sun; float sunI = sun != null ? sun.intensity : 0f;
            if (sun != null) { sun.intensity = sunI * 0.25f; _cleanup.Add(() => { if (sun) sun.intensity = sunI; }); }

            yield return new WaitForSeconds(0.8f);
            Say("prologue_radio");

            // shot 1: out at sea, beside the ship, the island dark behind it
            float nextFlash = 0.4f;
            Vector3 shipPos = shipStart;
            var camBase = shipStart + side * 22f + seaDir * 10f; camBase.y = waterY + 5f;
            ct.SetPositionAndRotation(camBase, Quaternion.LookRotation(shipStart + Vector3.up * 3f - camBase));
            yield return fx.FadeTo(0f, 1.2f);
            for (float t = 0; t < 6.5f; t += Time.deltaTime)
            {
                shipPos = Vector3.MoveTowards(shipPos, rocksAt, 2.2f * Time.deltaTime);
                Pose(ship, shipPos, toShore, t, 1f);
                ct.position = camBase + toShore * (t * 1.6f) + Vector3.up * Mathf.Sin(t * 0.8f) * 0.8f + Shake(0.12f, t);   // the camera rides the waves too
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(shipPos + Vector3.up * 3f - ct.position), Time.deltaTime * 2.5f);
                Lightning(ref nextFlash, t, fx);
                yield return null;
            }

            // shot 2: from the deck - lightning shows the rocks right ahead
            float d0 = Vector3.Distance(shipPos, rocksAt);
            fx.WhiteFlash(0.6f); Thunder(1f, 0.85f);
            for (float t = 0; t < 3.2f; t += Time.deltaTime)
            {
                shipPos = Vector3.MoveTowards(shipPos, rocksAt - toShore * 5f, Mathf.Max(2f, d0 / 3.2f) * Time.deltaTime);
                Pose(ship, shipPos, toShore, 6.5f + t, 1.3f);
                var eye = shipPos - toShore * 17f + side * 4f + Vector3.up * 10f + Shake(0.18f, t);   // high behind the stern: the ship, the rocks and the island ahead
                ct.position = eye;
                ct.rotation = Quaternion.LookRotation(Vector3.Lerp(shipPos, rocksAt, 0.6f) + Vector3.up * 1f - eye) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f) * 5f);
                Lightning(ref nextFlash, 6.5f + t, fx);
                yield return null;
            }

            // impact: the hull hits the rocks
            fx.WhiteFlash(0.9f);
            AudioLibrary.Play2D("Storm/sfx_thunder_crack_01", 1f, 0.45f, 0.55f);
            AudioLibrary.Play2D("Storm/sfx_thunder_crack_02", 0.9f, 0.6f, 0.7f);
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                if (ship != null) ship.transform.rotation = Quaternion.LookRotation(toShore) * Quaternion.Euler(-25f * (t / 0.6f), 0f, 35f * (t / 0.6f));
                ct.position += Shake(0.5f, t);
                yield return null;
            }
            yield return fx.FadeTo(1f, 0.2f);
            if (rain) rain.volume = 0.2f; if (wind) wind.volume = 0.15f;
            if (ship) Destroy(ship); if (rocks) Destroy(rocks);
            // under water... then silence, only the waves
            AudioLibrary.Play2D("UI/sfx_heartbeat_short", 0.5f, 0.7f, 0.75f);
            for (float t = 0; t < 2.5f; t += Time.deltaTime) { if (waves) waves.volume = Mathf.Lerp(1f, 0.35f, t / 2.5f); yield return null; }
        }

        static bool IsWater(Vector3 p, float waterY)
        {
            // water = nothing solid above the sea level there (the sea's own surface doesn't count)
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 120f, Vector3.down, 240f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                string n = h.collider.name.ToLowerInvariant();
                if (n.Contains("ocean") || n.Contains("water") || n.Contains("sea")) continue;
                if (h.point.y > waterY - 0.5f) return false;
            }
            return true;
        }

        GameObject Spawn(string name)
        {
            var prefab = Resources.Load<GameObject>(MadushaWorldFlow.Folder + name);
            if (prefab == null) return null;
            var go = Instantiate(prefab); _cleanup.Add(() => { if (go) Destroy(go); });
            return go;
        }

        static void Pose(GameObject ship, Vector3 pos, Vector3 heading, float t, float storm)
        {
            if (ship == null) return;
            float pitch = Mathf.Sin(t * 0.9f) * 9f * storm, roll = Mathf.Sin(t * 0.63f + 1f) * 12f * storm, heave = Mathf.Sin(t * 0.8f) * 1.2f * storm;
            ship.transform.SetPositionAndRotation(pos + Vector3.up * heave, Quaternion.LookRotation(heading) * Quaternion.Euler(pitch, Mathf.Sin(t * 0.3f) * 6f, roll));
        }

        static Vector3 Shake(float amount, float t) => new Vector3(Mathf.PerlinNoise(t * 3f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 3f) - 0.5f, Mathf.PerlinNoise(t * 3f, 7f) - 0.5f) * amount * 2f;

        static void Thunder(float vol, float pitch) => AudioLibrary.Play2D(Random.value < 0.5f ? "Storm/sfx_thunder_crack_01" : "Storm/sfx_thunder_crack_02", vol, pitch, pitch + 0.1f);

        static void Lightning(ref float next, float t, MadushaScreenFX fx)
        {
            if (t < next) return;
            next = t + Random.Range(1.4f, 2.6f);
            fx.WhiteFlash(Random.Range(0.25f, 0.45f)); Thunder(0.8f, Random.Range(0.85f, 1.05f));
        }

        static AudioClip WindClip()
        {
            const int SR = 22050; int n = SR * 4; var d = new float[n]; var rng = new System.Random(4); float a = 0f, b = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)rng.NextDouble() * 2f - 1f; a += 0.02f * (w - a); b += 0.002f * (a - b);
                float gust = 0.6f + 0.4f * Mathf.Sin(i / (float)SR * 1.7f) * Mathf.Sin(i / (float)SR * 0.6f);
                d[i] = (a - b) * 6f * gust;
            }
            int f = SR / 2; for (int i = 0; i < f; i++) { float k = i / (float)f; d[i] = d[i] * k + d[n - f + i] * (1f - k); }
            var c = AudioClip.Create("StormWind", n - f, 1, SR, false); var o = new float[n - f]; System.Array.Copy(d, o, n - f); c.SetData(o, 0); return c;
        }

        // ================= jungle: the monkey =================
        IEnumerator MonkeyReveal()
        {
            if (_playerCam == null) yield break;
            var eye = _playerCam.transform;
            var fwd = eye.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : _fpc.transform.forward;
            // a spot on the path ahead that the player can see
            Vector3 spot = Vector3.zero; bool found = false;
            foreach (var ang in new[] { 0f, 18f, -18f, 35f, -35f, 55f, -55f })
                foreach (var dist in new[] { 8f, 6.5f, 10f })
                {
                    var p = eye.position + Quaternion.Euler(0f, ang, 0f) * fwd * dist;
                    if (!Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var g, 14f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (g.normal.y < 0.6f || Physics.Linecast(eye.position, g.point + Vector3.up * 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    spot = g.point; found = true; break;
                }
            if (!found) yield break;
            var monkey = Spawn("Jungle_Monkey");
            if (monkey == null) yield break;

            var fx = MadushaScreenFX.I;
            var cam = CineCam(); var ct = cam.transform;
            ct.SetPositionAndRotation(eye.position, eye.rotation);
            float fov0 = cam.fieldOfView;
            var sideDir = Vector3.Cross(Vector3.up, (spot - eye.position).normalized);
            var from = spot + sideDir * 3.5f + Vector3.up * 1.8f;                      // it drops out of a tree beside the path
            var src = monkey.AddComponent<AudioSource>(); src.spatialBlend = 1f; src.minDistance = 3f; src.maxDistance = 40f;
            Clip(src, "Jungle/sfx_monkey_chatter", 0.9f);
            fx.StartCoroutine(fx.FadeTo(0f, 0.5f));

            // jump down onto the path
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                monkey.transform.position = Vector3.Lerp(from, spot, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.2f;
                monkey.transform.rotation = Quaternion.LookRotation(Flat(eye.position - monkey.transform.position));
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(monkey.transform.position + Vector3.up * 0.3f - ct.position), Time.deltaTime * 4f);
                yield return null;
            }
            // it stares... the camera pushes in
            for (float t = 0; t < 2.4f; t += Time.deltaTime)
            {
                monkey.transform.position = spot + Vector3.up * Mathf.Abs(Mathf.Sin(t * 5f)) * 0.06f;
                monkey.transform.rotation = Quaternion.LookRotation(Flat(eye.position - spot)) * Quaternion.Euler(0f, Mathf.Sin(t * 2.3f) * 15f, Mathf.Sin(t * 3.1f) * 10f);   // head tilts
                cam.fieldOfView = Mathf.Lerp(fov0, 32f, Mathf.SmoothStep(0f, 1f, t / 2.4f));
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(spot + Vector3.up * 0.35f - ct.position), Time.deltaTime * 3f);
                yield return null;
            }
            // screech and run off into the trees
            Clip(src, "Jungle/sfx_monkey_hiss", 1f);
            for (float t = 0; t < 0.35f; t += Time.deltaTime) { monkey.transform.position = spot + Vector3.up * Mathf.Sin(t / 0.35f * Mathf.PI) * 0.35f; yield return null; }
            var away = Flat(spot - eye.position).normalized; away = Quaternion.Euler(0f, Random.value < 0.5f ? 40f : -40f, 0f) * away;
            var pos = spot;
            for (float t = 0; t < 2f; t += Time.deltaTime)
            {
                pos += away * 7f * Time.deltaTime;
                if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out var g, 8f, ~0, QueryTriggerInteraction.Ignore)) pos.y = g.point.y;
                monkey.transform.position = pos + Vector3.up * Mathf.Abs(Mathf.Sin(t * 14f)) * 0.3f;
                monkey.transform.rotation = Quaternion.LookRotation(away) * Quaternion.Euler(Mathf.Sin(t * 28f) * 12f, 0f, 0f);
                cam.fieldOfView = Mathf.Lerp(32f, fov0, t / 2f);
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(monkey.transform.position - ct.position), Time.deltaTime * 2f);
                yield return null;
            }
            // look back to where we were going
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { ct.rotation = Quaternion.Slerp(ct.rotation, eye.rotation, t / 0.8f); cam.fieldOfView = fov0; yield return null; }
            fx.Message("Just a monkey... I hope.", 2.2f);
        }

        static void Clip(AudioSource s, string path, float vol) { var c = AudioLibrary.Load(path); if (c != null) s.PlayOneShot(c, vol); }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v : Vector3.forward; }

        AudioSource Loop(string path, float vol)
        {
            var clip = AudioLibrary.Load(path);
            if (clip == null) return null;
            var s = gameObject.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.volume = vol; s.spatialBlend = 0f; s.Play();
            return s;
        }
    }
}
