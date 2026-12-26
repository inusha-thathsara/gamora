using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using Gamora.Core;
using Gamora.Cutscenes;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// The realistic rescue helicopter. It rides on the team's helicopter object (whose flight and boarding code is not changed)
    /// and adds: the detailed model with a pilot, spinning-rotor blur, sliding doors, downwash, light beams, a film-like landing
    /// and a cabin shot while you fly out.
    /// SAFE BY DESIGN: if the prefab is missing or incomplete the team's helicopter simply stays visible, and if anything goes wrong
    /// during a shot the player's camera and controls come straight back and the normal landing carries on.
    /// Prefab: Resources/MadushaWorld/RescueHelicopter (built by Gamora > Madusha > World > 6. Build Rescue Helicopter).
    /// </summary>
    public class RescueHeli : MonoBehaviour
    {
        [Header("Parts (filled in by the builder)")]
        public Transform body, mainRotor, tailRotor, doorL, doorR, pilotBody, pilotHead;
        public Renderer mainDisc, tailDisc;
        public MeshFilter beam;
        public Material dust, debris;

        // positions on the model, in the helicopter's own space: nose = -Z, up = +Y, skids at y = 0
        public static readonly Vector3 Beacon = new(0f, 0.44f, 1f), Strobe = new(0f, 4.62f, 10.6f), NavLeft = new(1.76f, 2.8f, 9.9f), NavRight = new(-1.76f, 2.8f, 9.9f), Lamp = new(0f, 0.5f, -2.2f);
        const float LandingSeconds = 12f, TouchLead = 2.6f;       // the skids touch the pad this long before the team's own landing ends

        Transform _root; Vector3 _head0, _pilot0; Quaternion _headRest;
        Light _cabin, _panel, _key; float _keyPower, _keyUntil; ParticleSystem _dust, _debris; AudioSource _wash; readonly List<(Transform t, Light l)> _beams = new();
        Vector3 _last, _vel; float _pitch, _roll, _door, _doorTarget, _groundY, _nextGround, _wind; bool _hasGround, _landed, _broken;
        Vector3? _gaze; float _nod;

        /// <summary>Everything the helicopter needs is present and its shaders work on this machine.</summary>
        public bool Complete(out string why)
        {
            why = null;
            if (body == null || mainRotor == null || tailRotor == null || doorL == null || doorR == null) { why = "a model part is missing"; return false; }
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) { why = "no mesh on " + r.name; return false; }
                foreach (var m in r.sharedMaterials) if (m == null || m.shader == null || !m.shader.isSupported) { why = "a material on " + r.name + " can't be used"; return false; }
            }
            return true;
        }

        /// <summary>Puts the realistic helicopter on the team's one. Returns null (and changes nothing) if it can't.</summary>
        public static RescueHeli Fit(GameObject heli)
        {
            if (heli == null) return null;
            var have = heli.GetComponentInChildren<RescueHeli>(true); if (have != null) return have;
            var hidden = new List<Renderer>(); RescueHeli r = null;
            try
            {
                var src = Resources.Load<RescueHeli>(MadushaWorldFlow.Folder + "RescueHelicopter");
                if (src == null) { Debug.LogWarning("[Madusha] rescue helicopter prefab not found - using the original helicopter."); return null; }
                if (!src.Complete(out var why)) { Debug.LogWarning("[Madusha] rescue helicopter not complete (" + why + ") - using the original helicopter."); return null; }
                foreach (var old in heli.GetComponentsInChildren<Renderer>(true)) if (old.enabled) hidden.Add(old);
                r = Instantiate(src, heli.transform, false); r.name = "RescueHelicopter";
                r.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                r.Setup(heli.transform);
                foreach (var old in hidden) old.enabled = false;
                return r;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Madusha] rescue helicopter could not be set up - using the original helicopter. " + e.Message);
                foreach (var old in hidden) if (old != null) old.enabled = true;
                if (r != null) Destroy(r.gameObject);
                return null;
            }
        }

        void Setup(Transform root)
        {
            _root = root; _last = root.position;
            if (pilotHead != null) { _head0 = pilotHead.localPosition; _headRest = Quaternion.identity; }
            if (pilotBody != null) _pilot0 = pilotBody.localPosition;
            _cabin = Point("CabinLight", new Vector3(0f, 2.3f, 0.2f), new Color(1f, 0.3f, 0.17f), 5f, 0f);
            _panel = Point("PanelLight", new Vector3(-0.15f, 2.12f, -2.05f), new Color(0.55f, 0.95f, 0.88f), 2.6f, 0.9f);
            _key = Point("KeyLight", new Vector3(0f, 6f, -6f), Color.white, 34f, 0f); _key.enabled = false;
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Spot) { l.transform.SetParent(transform, false); AddBeam(l); }         // the nose lights move with the model you see
            if (beam != null) beam.gameObject.SetActive(false);
            if (dust != null) _dust = Downwash();
            if (debris != null) _debris = Debris();
            var clip = StoryFX.Sfx("heli_wash");
            if (clip != null) { _wash = gameObject.AddComponent<AudioSource>(); _wash.clip = clip; _wash.loop = true; _wash.playOnAwake = true; _wash.volume = 0f; _wash.spatialBlend = 1f; _wash.minDistance = 7f; _wash.maxDistance = 45f; if (isActiveAndEnabled) _wash.Play(); }
        }

        Light Point(string n, Vector3 at, Color c, float range, float power)
        {
            var g = new GameObject(n); g.transform.SetParent(transform, false); g.transform.localPosition = at;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = power; l.shadows = LightShadows.None; return l;
        }

        /// <summary>A visible shaft of light in the rain for one of the helicopter's spotlights.</summary>
        public void AddBeam(Light l)
        {
            if (beam == null || l == null) return;
            var b = Instantiate(beam.gameObject, l.transform, false); b.name = "Beam"; b.SetActive(true);
            b.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); b.transform.localScale = new Vector3(6f, 6f, 26f);
            _beams.Add((b.transform, l));
        }

        /// <summary>A soft film light on the helicopter so its red paint and the markings read at night. Fades by itself when no longer asked for.</summary>
        public void KeyLight(Vector3 at, Color c, float power)
        {
            if (_key == null) return;
            _key.transform.position = at; _key.color = c; _keyPower = power; _keyUntil = Time.time + 0.12f;
        }

        // ================= every frame =================
        void LateUpdate()
        {
            if (_root == null) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (_broken) { if (mainRotor != null) mainRotor.Rotate(0f, 1480f * dt, 0f, Space.Self); if (tailRotor != null) tailRotor.Rotate(2300f * dt, 0f, 0f, Space.Self); return; }
            try
            {
                Fly(dt); Spin(dt); Doors(dt); Pilot(dt); Wash(dt); Beams();
                if (_shot != Shot.None) Film(dt);
            }
            catch (System.Exception e)
            {
                _broken = true; Debug.LogWarning("[Madusha] rescue helicopter effects stopped, the game carries on. " + e);
                EndFilm(true); transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); QuietDust();
                if (doorL != null) doorL.localPosition = new Vector3(0.09f, 0f, 1.42f); if (doorR != null) doorR.localPosition = new Vector3(-0.09f, 0f, 1.42f);   // you must still be able to get in
            }
        }

        void OnDisable() { if (_shot != Shot.None) EndFilm(true); }
        void QuietDust() { if (_dust != null) _dust.Stop(true, ParticleSystemStopBehavior.StopEmitting); if (_debris != null) _debris.Stop(true, ParticleSystemStopBehavior.StopEmitting); if (_wash != null) _wash.volume = 0f; }

        void Fly(float dt)
        {
            var step = _root.position - _last; _last = _root.position;
            var v = step / dt; if (v.magnitude > 90f) v = _vel;                               // a jump, not flight
            _vel = Vector3.Lerp(_vel, v, 1f - Mathf.Exp(-dt * 3f));
            if (_path) { if (Descend(dt)) return; }
            var local = _root.InverseTransformDirection(_vel);
            bool still = _landed && _vel.sqrMagnitude < 0.2f;
            // nose down when it moves forward (nose = -Z), leaning into sideways movement, never quite still in the storm
            float t = Time.time, p = still ? 0f : Mathf.Clamp(local.z * 0.45f, -11f, 9f), r = still ? 0f : Mathf.Clamp(-local.x * 0.7f, -9f, 9f);
            _pitch = Mathf.Lerp(_pitch, p, dt * 1.6f); _roll = Mathf.Lerp(_roll, r, dt * 1.6f);
            float n = still ? 0.05f : 1f;
            transform.localRotation = Quaternion.Euler(_pitch + (Mathf.PerlinNoise(t * 0.7f, 1f) - 0.5f) * 2.4f * n, (Mathf.PerlinNoise(2f, t * 0.5f) - 0.5f) * 2f * n, _roll + (Mathf.PerlinNoise(t * 0.8f, 5f) - 0.5f) * 3f * n);
            transform.localPosition = still ? new Vector3(0f, Mathf.Sin(t * 43f) * 0.004f, 0f) : new Vector3(0f, (Mathf.PerlinNoise(t * 0.6f, 9f) - 0.5f) * 0.5f, 0f);
            if (_landed && _root.position.y > _padY + 2f) _landed = false;
            if (_landed && !_path && _shot == Shot.None && _len > 0f) PadLight();                       // while you walk to the open door                     // on the way out again
        }

        void Spin(float dt)
        {
            mainRotor.Rotate(0f, 1480f * dt, 0f, Space.Self); tailRotor.Rotate(2300f * dt, 0f, 0f, Space.Self);
            if (mainDisc != null) mainDisc.transform.Rotate(0f, 610f * dt, 0f, Space.Self);
            if (tailDisc != null) tailDisc.transform.Rotate(900f * dt, 0f, 0f, Space.Self);
        }

        void Doors(float dt)
        {
            _door = Mathf.MoveTowards(_door, _doorTarget, dt / 1.05f);
            float o = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_door / 0.22f)) * 0.09f, z = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 1f, _door)) * 1.42f;   // out a little, then back along the rail
            doorL.localPosition = new Vector3(o, 0f, z); doorR.localPosition = new Vector3(-o, 0f, z);
            if (_cabin != null) _cabin.intensity = Mathf.Lerp(0.4f, 2.1f, _door) * (0.94f + 0.06f * Mathf.Sin(Time.time * 31f));
        }

        public void OpenDoors(bool open)
        {
            float to = open ? 1f : 0f; if (Mathf.Approximately(to, _doorTarget)) return;
            _doorTarget = to; StoryFX.OneShotAt(StoryFX.Sfx("heli_door"), transform.TransformPoint(new Vector3(0f, 1.5f, 0f)), 0.9f);
        }

        void Pilot(float dt)
        {
            if (pilotHead == null) return;
            float t = Time.time; Quaternion want;
            if (_gaze.HasValue)
            {
                var d = transform.InverseTransformPoint(_gaze.Value) - pilotHead.localPosition;
                want = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(-d.normalized) : _headRest;              // his face looks along -Z
            }
            else want = Quaternion.Euler(-4f + (Mathf.PerlinNoise(t * 0.35f, 3f) - 0.5f) * 22f, (Mathf.PerlinNoise(7f, t * 0.4f) - 0.5f) * 85f, 0f);   // scanning
            want = Quaternion.RotateTowards(_headRest, want, _shot == Shot.Cabin ? 98f : _shot == Shot.Landing ? 48f : 70f);
            if (_nod > 0f) { _nod -= dt; want *= Quaternion.Euler(-Mathf.Abs(Mathf.Sin(_nod * 5.2f)) * 13f, 0f, 0f); }
            pilotHead.localRotation = Quaternion.Slerp(pilotHead.localRotation, want, 1f - Mathf.Exp(-dt * 5f));
            var shiver = new Vector3(0f, Mathf.Sin(t * 37f) * 0.0016f, 0f);
            pilotHead.localPosition = _head0 + shiver; if (pilotBody != null) pilotBody.localPosition = _pilot0 + shiver;
        }

        void Beams()
        {
            if (_key != null) { _key.intensity = Mathf.MoveTowards(_key.intensity, Time.time < _keyUntil ? _keyPower : 0f, Time.deltaTime * 160f); _key.enabled = _key.intensity > 0.05f; }
            foreach (var (t, l) in _beams)
            {
                if (t == null || l == null) continue;
                bool on = l.isActiveAndEnabled && l.intensity > 0.5f; if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                if (!on) continue;
                float len = 26f; if (_hasGround && l.transform.forward.y < -0.05f) len = Mathf.Clamp((l.transform.position.y - _groundY) / -l.transform.forward.y, 0.5f, 26f);
                float r = Mathf.Tan(l.spotAngle * 0.36f * Mathf.Deg2Rad) * len / 0.262f; t.localScale = new Vector3(r, r, len);
            }
        }

        // ================= downwash =================
        void Wash(float dt)
        {
            var at = transform.position;
            if (Time.time >= _nextGround)
            {
                _nextGround = Time.time + 0.15f; _hasGround = false; float best = float.MinValue;
                foreach (var h in Physics.RaycastAll(at + Vector3.up, Vector3.down, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(_root) && h.point.y > best && h.collider.GetComponentInParent<FirstPersonController>() == null) { best = h.point.y; _hasGround = true; _groundY = best; }
            }
            float height = _hasGround ? Mathf.Max(0f, at.y - _groundY) : 99f;
            _wind = Mathf.Lerp(_wind, Mathf.Pow(Mathf.Clamp01(1f - height / 15f), 1.5f) * (_landed ? 0.42f : 1f), dt * 2f);
            var ground = new Vector3(at.x, _groundY + 0.25f, at.z) + _root.forward * 1.5f;
            if (_dust != null) { _dust.transform.SetPositionAndRotation(ground, Quaternion.Euler(-90f, 0f, 0f)); var e = _dust.emission; e.rateOverTime = _wind * 62f; }
            if (_debris != null) { _debris.transform.SetPositionAndRotation(ground, Quaternion.Euler(-90f, 0f, 0f)); var e = _debris.emission; e.rateOverTime = _wind * 85f; }
            if (_wash != null) { _wash.volume = _wind * 0.75f; if (!_wash.isPlaying && _wash.isActiveAndEnabled) _wash.Play(); }
        }

        ParticleSystem Puffs(string n, Material m, int max)
        {
            var g = new GameObject(n); g.transform.SetParent(transform, false); var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.loop = true; main.playOnAwake = true; main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 5.2f; sh.radiusThickness = 0.6f; sh.arc = 360f;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var e = ps.emission; e.rateOverTime = 0f; return ps;
        }

        ParticleSystem Downwash()
        {
            var ps = Puffs("Downwash", dust, 150); var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.3f); main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f); main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.55f, 0.46f, 0.34f), new Color(0.55f, 0.56f, 0.58f, 0.24f)); main.gravityModifier = -0.02f;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 2.2f; lim.dampen = 0.07f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 2.1f));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
            Fade(ps, 0.12f); ps.Play(); return ps;
        }

        ParticleSystem Debris()
        {
            var ps = Puffs("Debris", debris, 170); var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 19f); main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.075f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.20f, 0.23f, 0.12f, 1f), new Color(0.55f, 0.6f, 0.66f, 0.6f)); main.gravityModifier = 0.25f;
            var no = ps.noise; no.enabled = true; no.strength = 2.2f; no.frequency = 0.6f;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 1.4f;
            Fade(ps, 0.05f); ps.Play(); return ps;
        }

        static void Fade(ParticleSystem ps, float up)
        {
            var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, up), new GradientAlphaKey(0.5f, 0.55f), new GradientAlphaKey(0f, 1f) }); c.color = g;
        }

        // ================= the landing: its own flight path inside the team's descent =================
        bool _path; float _t, _len, _touch, _padY; Vector3 _from, _pad; Quaternion _fromRot, _padRot; bool _touched, _filmed;
        static FieldInfo Field(string n) => typeof(HelicopterFinaleController).GetField(n, BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>Call right before the team's TriggerStormFinale: gives the descent time for a proper landing.</summary>
        public void PrepareLanding(HelicopterFinaleController fin)
        {
            _len = 7.5f; _broken = false;
            try
            {
                var d = Field("descentDuration"); if (d == null || fin == null) return;
                d.SetValue(fin, LandingSeconds); _len = (float)d.GetValue(fin);
            }
            catch (System.Exception e) { Debug.LogWarning("[Madusha] landing keeps its original length. " + e.Message); }
        }

        /// <summary>Call right after TriggerStormFinale: flies the landing and films it. The player gets control back before the team's landing ends.</summary>
        public void PlayLanding(HelicopterFinaleController fin, FirstPersonController fpc, Vector3 pad)
        {
            if (fin == null || fin.HelicopterLanded || _broken) return;
            if (_len < 5f) _len = 7.5f;
            _pad = pad; _padY = pad.y; _padRot = Quaternion.Euler(0f, -22f, 0f); _from = _root.position; _fromRot = _root.rotation;       // -22 degrees: how the team's descent ends
            _t = 0f; _touch = _len - TouchLead * Mathf.Min(1f, _len / LandingSeconds); _touched = false; _landed = false; _path = true;
            StartFilm(Shot.Landing, fpc); _filmed = Filming;
        }

        /// <summary>One frame of the landing. False once the team's own position is right again.</summary>
        bool Descend(float dt)
        {
            _t += dt;
            if (_t >= _len) { _path = false; _landed = true; _vel = Vector3.zero; _pitch = _roll = 0f; if (!_touched) Touch(); transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); return false; }
            float a = _touch * 0.76f, u = Mathf.Clamp01(_t / a), glide = 1f - Mathf.Pow(1f - u, 2.1f), hover = 4.2f;
            var p = Vector3.Lerp(_from, _pad, glide); p.x += Mathf.Sin(u * Mathf.PI) * 7f * (1f - u);                                     // a curve in out of the storm
            if (_filmed) p += new Vector3(9f, 0f, 0f) * Mathf.Pow(1f - u, 1.4f);                                                          // beside the hilltop, so the first shot sees it clearly
            float drop = Mathf.Clamp01((_t - a * 0.86f) / (_touch - a * 0.86f));
            p.y = Mathf.Lerp(_from.y + (_filmed ? 7f : 0f), _pad.y + hover, Mathf.SmoothStep(0f, 1f, Mathf.Pow(u, 0.8f))) - hover * (drop < 1f ? drop * drop * (3f - 2f * drop) * 0.92f + drop * 0.08f : 1f);
            float air = 1f - drop, tt = Time.time;
            p += new Vector3(Mathf.PerlinNoise(tt * 0.6f, 0f) - 0.5f, (Mathf.PerlinNoise(0f, tt * 0.7f) - 0.5f) * 0.6f, Mathf.PerlinNoise(tt * 0.5f, 8f) - 0.5f) * (1.1f * air);
            float flare = Mathf.Sin(Mathf.Clamp01((u - 0.3f) / 0.7f) * Mathf.PI) * 13f + 2.2f * air, bank = Mathf.Cos(u * Mathf.PI) * -11f * (1f - u) + (Mathf.PerlinNoise(tt * 0.9f, 4f) - 0.5f) * 5f * air;
            var yaw = Quaternion.Slerp(Quaternion.Euler(0f, _fromRot.eulerAngles.y, 0f), _padRot, Mathf.SmoothStep(0f, 1f, u));
            var q = yaw * Quaternion.Euler(flare - 5f * (1f - u), 0f, bank);                                                                 // + = nose up (nose is -Z)
            if (_t >= _touch)
            {
                if (!_touched) Touch();
                float k = _t - _touch; p = _pad + Vector3.down * (0.07f * Mathf.Exp(-k * 5f) * Mathf.Cos(k * 13f)); q = _padRot * Quaternion.Euler(-1.3f * Mathf.Exp(-k * 4f) * Mathf.Cos(k * 9f), 0f, 0.8f * Mathf.Exp(-k * 3.5f) * Mathf.Sin(k * 11f));
                if (k > 0.55f) OpenDoors(true);
            }
            transform.SetPositionAndRotation(p, q); return true;
        }

        void Touch()
        {
            _touched = true; _landed = true;
            StoryFX.OneShotAt(StoryFX.Sfx("heli_touchdown"), _pad, 1f); _shake = 0.16f;
            if (_dust != null) _dust.Emit(26);
        }

        // ================= filming =================
        enum Shot { None, Landing, Cabin }
        Shot _shot; Camera _cam, _playerCam; FirstPersonController _fpc; PlayerStats _stats; float _ft, _filmStarted, _shake, _skip; List<Canvas> _hidden; Gamora.UI.GameFlowOverlay _menus; bool _controlsWereEnabled; TextMeshProUGUI _hint;
        Vector3 _camA, _camD, _stand; bool _handBack; Vector3 _eye0; Quaternion _eyeRot0; int _cut = -1; float _side; JungleRain[] _rain;
        public bool Filming => _shot != Shot.None;
        /// <summary>The skids are on the pad (a moment before the team's landing ends).</summary>
        public bool Touched => _touched && !_broken;

        void StartFilm(Shot shot, FirstPersonController fpc)
        {
            if (_shot != Shot.None) EndFilm(true);
            if (fpc == null) return;
            _stats = fpc.GetComponent<PlayerStats>(); if (_stats != null && _stats.IsDead) return;
            _playerCam = Camera.main != null && Camera.main.transform.IsChildOf(fpc.transform) ? Camera.main : fpc.GetComponentInChildren<Camera>();
            if (_playerCam == null) return;
            _fpc = fpc; _ft = 0f; _filmStarted = Time.unscaledTime; _skip = 0f; _shake = 0f; _cut = -1; _handBack = false;
            _eye0 = _playerCam.transform.position; _eyeRot0 = _playerCam.transform.rotation;
            _shot = shot;                                                                   // from here on EndFilm puts everything back
            _cam = StoryFX.CineCam("RescueHeliCamera"); _cam.transform.SetPositionAndRotation(_eye0, _eyeRot0); _cam.fieldOfView = _playerCam.fieldOfView;
            _cam.clearFlags = _playerCam.clearFlags; _cam.backgroundColor = _playerCam.backgroundColor; _cam.nearClipPlane = 0.06f;
            _hidden = StoryFX.HideTeamCanvases();
            MadushaScreenFX.I.Letterbox(true, 0.5f);
            if (shot == Shot.Landing)
            {
                _controlsWereEnabled = _fpc.enabled; _fpc.enabled = false;
                var menus = FindAnyObjectByType<Gamora.UI.GameFlowOverlay>(); if (menus != null && menus.enabled) { menus.CinematicInputBlocked = true; _menus = menus; }
                PlacePlayer(); PickCameras();
                _hint = MadushaUI.Text(MadushaUI.MakeCanvas(transform, "SkipHint", 535).transform, new Vector2(0.75f, 0.015f), new Vector2(0.99f, 0.06f), 18, MadushaUI.Muted, FontStyles.Normal, TextAlignmentOptions.Right);
                _hint.text = MadushaUI.Keys("Hold [Space] to skip");
            }
            _playerCam.enabled = false; _cam.tag = "MainCamera";
            _rain = FindObjectsByType<JungleRain>(); foreach (var r in _rain) r.follow = _cam.transform;
        }

        /// <summary>Stops filming. giveBack: the player's camera, controls and HUD return. false: the ending has taken over the camera.</summary>
        public void EndFilm(bool giveBack)
        {
            if (_shot == Shot.None) return;
            var was = _shot; _shot = Shot.None; _gaze = null;
            if (_rain != null) foreach (var r in _rain) if (r != null) r.follow = null;
            _rain = null;
            if (_cam != null) { _cam.enabled = false; _cam.tag = "Untagged"; Destroy(_cam.gameObject); _cam = null; }
            if (_hint != null) { Destroy(_hint.canvas.gameObject); _hint = null; }
            if (giveBack && _playerCam != null) _playerCam.enabled = true;
            if (was == Shot.Landing)
            {
                if (_menus != null) _menus.CinematicInputBlocked = false;
                if (_fpc != null && (_stats == null || !_stats.IsDead)) _fpc.enabled = _controlsWereEnabled;
            }
            _menus = null;
            if (giveBack) { StoryFX.Show(_hidden); if (MadushaScreenFX.Exists) MadushaScreenFX.I.Letterbox(false, 0.6f); }
            _hidden = null;
        }

        /// <summary>The player waits beside the pad, clear of the skids, the flares and any fire, on the side they were already on.</summary>
        void PlacePlayer()
        {
            _stand = _fpc.transform.position;
            var cc = _fpc.GetComponent<CharacterController>(); var right = _padRot * Vector3.right; var d = _stand - _pad; d.y = 0f;
            _side = Vector3.Dot(d, right) >= 0f ? 1f : -1f;
            float feet = cc != null ? (cc.center.y - cc.height * 0.5f) * _fpc.transform.lossyScale.y - cc.skinWidth : -1f, h = cc != null ? cc.height : 1.8f, rad = cc != null ? cc.radius : 0.4f;
            var fires = new List<Vector3>(); foreach (var ps in FindObjectsByType<ParticleSystem>()) if (ps.name == "Fire") fires.Add(ps.transform.position);
            foreach (var s in new[] { _side, -_side })
                foreach (float r in new[] { 9.5f, 8.6f, 10.8f, 12f })
                    foreach (float ang in new[] { 0f, 10f, -10f, 20f, -20f, 32f, -32f })
                    {
                        var at = _pad + Quaternion.Euler(0f, ang, 0f) * (right * s) * r;
                        if (!Physics.Raycast(at + Vector3.up * 6f, Vector3.down, out var g, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        if (g.normal.y < 0.75f || Mathf.Abs(g.point.y - _pad.y) > 1.6f) continue;
                        if (Physics.CheckCapsule(g.point + Vector3.up * (rad + 0.12f), g.point + Vector3.up * (h - rad), rad, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        bool hot = false; foreach (var f in RescueFlow.Flares) if (f != null && (f.position - g.point).sqrMagnitude < 2.5f) hot = true;
                        foreach (var f in fires) if ((f - g.point).sqrMagnitude < 9f) hot = true;
                        if (hot || Physics.Linecast(g.point + Vector3.up * 1.6f, _pad + Vector3.up * 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        _side = s; bool on = cc != null && cc.enabled; if (on) cc.enabled = false;
                        var look = _pad - g.point; look.y = 0f;
                        _fpc.transform.SetPositionAndRotation(new Vector3(g.point.x, g.point.y - feet, g.point.z), Quaternion.LookRotation(look));
                        if (on) cc.enabled = true;
                        _stand = _fpc.transform.position; return;
                    }
            // nowhere better found: stay where you are, just make sure you're not under the skids
        }

        /// <summary>Low camera spots around the pad that really see it.</summary>
        void PickCameras()
        {
            // the spot with the clearest view of the way in (trees and tents have no colliders, so their bounds are checked)
            var way = new[] { Vector3.Lerp(_from, _pad + Vector3.up * 8f, 0.12f), Vector3.Lerp(_from, _pad + Vector3.up * 8f, 0.4f), Vector3.Lerp(_from, _pad + Vector3.up * 8f, 0.65f) };
            var things = new List<Bounds>();
            foreach (var r in FindObjectsByType<MeshRenderer>()) { var b = r.bounds; float big = Mathf.Max(b.size.x, b.size.z); if (r.enabled && big > 0.8f && big < 24f && !r.transform.IsChildOf(_root)) things.Add(b); }
            int Blocked(Vector3 at) { int n = 0; foreach (var w in way) { var d = w - at; float far = d.magnitude - 9f; var ray = new Ray(at, d); foreach (var b in things) if (b.IntersectRay(ray, out float hit) && hit < far) n++; } return n; }
            int best = int.MaxValue;
            foreach (var o in new[] { new Vector3(1.5f, 0.85f, -10.8f), new Vector3(-2.2f, 0.9f, -10.5f), new Vector3(5f, 0.9f, -9.4f), new Vector3(-6f, 0.9f, -8.8f), new Vector3(8.5f, 1f, -6f), new Vector3(-9f, 1f, -5f), new Vector3(3f, 0.8f, -5f), new Vector3(-3f, 0.8f, -4f), new Vector3(10f, 1f, 1f), new Vector3(-10f, 1f, 1f) })
            {
                var at = Spot(new[] { o }); int n = Blocked(at); if (n < best) { best = n; _camA = at; }
            }
            var right = _padRot * Vector3.right * _side; var fwd = _padRot * Vector3.forward;
            _camD = Spot(new[] { right * 8.2f - fwd * 5.4f + Vector3.up * 0.55f, right * 8.6f + fwd * 3.5f + Vector3.up * 0.6f, right * 7.6f - fwd * 2f + Vector3.up * 0.7f, right * 7.5f + Vector3.up * 1.2f });
        }

        Vector3 Spot(Vector3[] options)
        {
            foreach (var o in options)
            {
                var at = _pad + new Vector3(o.x, 0f, o.z); float y = _pad.y;
                if (Physics.Raycast(at + Vector3.up * 6f, Vector3.down, out var g, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { if (Mathf.Abs(g.point.y - _pad.y) > 1.8f) continue; y = g.point.y; }
                at.y = y + o.y;
                if (Physics.CheckSphere(at, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || Physics.Linecast(at, _pad + Vector3.up * 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                return at;
            }
            return _pad + new Vector3(options[0].x, 2.4f, options[0].z);                    // above any clutter
        }

        /// <summary>Call when the player boards: once you're sitting inside, the camera looks at the pilot, then out of the open door.</summary>
        public void PlayBoarding(FirstPersonController fpc)
        {
            if (_broken || fpc == null) return;
            _path = false; _landed = true; OpenDoors(true);
            _side = _root.InverseTransformPoint(fpc.transform.position).x >= 0f ? 1f : -1f;
            StartCoroutine(WaitThenFilm(fpc));
        }

        System.Collections.IEnumerator WaitThenFilm(FirstPersonController fpc)
        {
            for (float t = 0; t < 6f && fpc != null && fpc.transform.parent != _root; t += Time.deltaTime) yield return null;
            if (fpc == null || fpc.transform.parent != _root || QuestState.Escaped || _broken) yield break;
            StartFilm(Shot.Cabin, fpc);
        }

        void Film(float dt)
        {
            if (_cam == null || _playerCam == null || Time.unscaledTime - _filmStarted > 30f || (_stats != null && _stats.IsDead)) { EndFilm(true); return; }
            _ft += dt; _shake = Mathf.MoveTowards(_shake, 0f, dt * 0.16f);
            if (_shot == Shot.Landing) FilmLanding(dt); else FilmCabin(dt);
            if (_cam == null) return;
            if (_shot == Shot.Landing) _cam.nearClipPlane = _cut == 3 ? 0.06f : 0.2f;
            float s = 0.012f + _wind * 0.03f + _shake, t = Time.time;                       // the rotor wash shakes the camera
            _cam.transform.position += (new Vector3(Mathf.PerlinNoise(t * 13f, 0f), Mathf.PerlinNoise(0f, t * 14f), Mathf.PerlinNoise(t * 12f, 6f)) - Vector3.one * 0.5f) * s * (_handBack ? 0.3f : 1f);
        }

        static void Aim(Transform c, Vector3 pos, Vector3 at, float roll = 0f) { c.position = pos; var d = at - pos; if (d.sqrMagnitude > 0.001f) c.rotation = Quaternion.LookRotation(d) * Quaternion.Euler(0f, 0f, roll); }

        void FilmLanding(float dt)
        {
            var kb = Keyboard.current; _skip = kb != null && kb.spaceKey.isPressed ? _skip + Time.unscaledDeltaTime : 0f;
            if (_hint != null) _hint.alpha = 0.55f + 0.45f * Mathf.Clamp01(_skip / 0.6f);
            float end = _len - 0.2f;                                                        // always over before the team's landing (boarding needs the player's camera)
            if (_skip > 0.6f || _t >= end || !_path) { EndFilm(true); return; }
            float k = _len / LandingSeconds, t = _t / k; var c = _cam.transform; var mid = transform.TransformPoint(new Vector3(0f, 1.9f, 0.6f));
            int cut = t < 3.4f ? 0 : t < 5.9f ? 1 : t < 7.7f ? 2 : 3;
            if (cut != _cut) { _cut = cut; if (cut == 0) { MadushaScreenFX.I.WhiteFlash(0.45f); AudioLibrary.Play2D("Storm/sfx_thunder_crack_01", 0.7f, 0.7f, 0.8f); } }
            switch (cut)
            {
                case 0:     // out of the storm: from the ground behind a burning flare
                    float a = t / 3.4f; _cam.fieldOfView = Mathf.Lerp(24f, 52f, Mathf.SmoothStep(0f, 1f, a)); KeyLight(transform.TransformPoint(new Vector3(1.5f, -4.5f, -7f)), new Color(1f, 0.6f, 0.46f), 60f);
                    Aim(c, _camA + Vector3.up * (0.25f * a), Vector3.Lerp(mid, _pad + Vector3.up * 5f, 0.12f), -2f); _gaze = _pad; break;
                case 1:     // the pilot, close, through the windscreen
                    float b = (t - 3.4f) / 2.5f; _cam.fieldOfView = Mathf.Lerp(28f, 20f, b); _gaze = b < 0.4f ? null : _pad + Vector3.up;
                    KeyLight(transform.TransformPoint(new Vector3(-3.2f, 3.4f, -4.6f)), new Color(0.72f, 0.84f, 1f), 24f);
                    Aim(c, transform.TransformPoint(Vector3.Lerp(new Vector3(-2.25f, 2.3f, -4.35f), new Vector3(-1.75f, 2.24f, -4.2f), b)), transform.TransformPoint(new Vector3(-0.50f, 1.99f, -1.45f)), transform.eulerAngles.z > 180f ? (transform.eulerAngles.z - 360f) * 0.4f : transform.eulerAngles.z * 0.4f); break;
                case 2:     // from above: the rotor, the ring of flares, the pad coming up
                    float e = (t - 5.9f) / 1.8f; _cam.fieldOfView = 56f; _gaze = _pad; KeyLight(transform.TransformPoint(new Vector3(-5f, 9f, 3f)), new Color(0.7f, 0.8f, 1f), 55f);
                    Aim(c, transform.TransformPoint(new Vector3(-2.5f + e * 1.2f, 11.5f - e * 1.2f, 8.5f)), _pad + _padRot * new Vector3(0f, 0f, -1.5f), 5f - e * 4f); break;
                default:    // on the ground beside the pad: the skids touch, the door slides open - then back into your eyes
                    float g = t - 7.7f, back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end / k - 1.05f, end / k, t)); _gaze = _playerCam.transform.position; _handBack = back > 0f;
                    PadLight(); var low = _camD + _padRot * Vector3.forward * (g * 0.22f); Aim(c, low, Vector3.Lerp(mid, transform.TransformPoint(new Vector3(0f, 1.2f, 0f)), Mathf.Clamp01(g / 2f)));
                    _cam.fieldOfView = Mathf.Lerp(Mathf.Lerp(48f, 42f, g / 4f), _playerCam.fieldOfView, back);
                    if (back > 0f) { c.position = Vector3.Lerp(c.position, _playerCam.transform.position, back); c.rotation = Quaternion.Slerp(c.rotation, _playerCam.transform.rotation, back); }
                    break;
            }
        }

        /// <summary>Stands in for the camp's floodlight on the side of the pad where you wait.</summary>
        void PadLight() => KeyLight(_pad + _padRot * new Vector3(_side * 8f, 5.5f, -4.5f), new Color(1f, 0.86f, 0.72f), 34f);

        void FilmCabin(float dt)
        {
            var c = _cam.transform; float t = _ft; var eye = transform;
            Vector3 P(Vector3 v) => eye.TransformPoint(v);
            Vector3 atPilot = P(new Vector3(0.27f, 2.0f, -0.40f)), atDoor = P(new Vector3(_side * 0.94f, 1.9f, 0.02f)), pilot = P(new Vector3(-0.38f, 2.03f, -1.40f));
            var rPilot = Quaternion.LookRotation(pilot - atPilot, eye.up);
            // out of the door and down to the burning flares, as far as you can lean
            var outward = (eye.right * _side - eye.up * 0.35f).normalized; var down = _pad + Vector3.up - atDoor;
            var rOut = Quaternion.LookRotation(down.sqrMagnitude > 9f ? Vector3.RotateTowards(outward, down.normalized, 44f * Mathf.Deg2Rad, 0f) : outward, Vector3.Lerp(eye.up, Vector3.up, 0.5f));
            KeyLight(P(new Vector3(0.05f, 2.35f, -1.0f)), new Color(0.85f, 0.95f, 1f), t < 3.2f ? 1.1f : 0f);
            float a = Mathf.SmoothStep(0f, 1f, t / 0.9f), b = Mathf.SmoothStep(0f, 1f, (t - 2.7f) / 1.1f);
            var pos = Vector3.Lerp(Vector3.Lerp(_playerCam.transform.position, atPilot, a), atDoor, b);
            var rot = Quaternion.Slerp(Quaternion.Slerp(_playerCam.transform.rotation, rPilot, a), rOut, b);
            c.SetPositionAndRotation(pos, rot); _cam.fieldOfView = Mathf.Lerp(Mathf.Lerp(_playerCam.fieldOfView, 46f, a), 64f, b);
            // he looks round at you, nods, and turns back to the storm
            _gaze = t > 0.35f && t < 2.5f ? pos : null; if (t > 1.35f && t - dt <= 1.35f) _nod = 0.9f;
            if (QuestState.Escaped) EndFilm(false);
        }
    }
}
