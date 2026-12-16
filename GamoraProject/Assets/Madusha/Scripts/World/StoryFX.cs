using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>Shared helpers for the ending chapters: voice lines, camera shake, generated sounds, the shadow figure.</summary>
    public static class StoryFX
    {
        // ---------------- voice ----------------
        public static void Say(string key)
        {
            if (!StoryLines.Has(key)) return;
            var l = StoryLines.Get(key);
            MadushaVoice.I.SayNow(key, l.speaker, l.text);
        }
        public static float Length(string key) => StoryLines.Has(key) ? MadushaVoice.Duration(key, StoryLines.Get(key).text) : 0f;

        // ---------------- camera shake ----------------
        public static void Shake(float strength, float seconds)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var host = cam.GetComponent<ShakeHost>() ?? cam.gameObject.AddComponent<ShakeHost>();
            host.Add(strength, seconds);
        }

        class ShakeHost : MonoBehaviour
        {
            float _s, _until; Vector3 _applied;
            public void Add(float s, float t) { _s = Mathf.Max(_s, s); _until = Mathf.Max(_until, Time.time + t); }
            void LateUpdate()
            {
                transform.localPosition -= _applied; _applied = Vector3.zero;
                if (Time.time > _until) { _s = 0f; return; }
                float k = (_until - Time.time) * 3f; k = Mathf.Clamp01(k);
                _applied = new Vector3(Mathf.PerlinNoise(Time.time * 25f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 25f) - 0.5f, 0f) * (_s * k);
                transform.localPosition += _applied;
            }
            void OnDisable() { transform.localPosition -= _applied; _applied = Vector3.zero; }
        }

        // ---------------- hide / show the team's HUD during my cinematics ----------------
        public static List<Canvas> HideTeamCanvases()
        {
            var hidden = new List<Canvas>();
            foreach (var c in Object.FindObjectsByType<Canvas>())
                if (c.isRootCanvas && c.enabled && c.GetComponent<MadushaCanvasTag>() == null && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; hidden.Add(c); }
            return hidden;
        }
        public static void Show(List<Canvas> list) { if (list != null) foreach (var c in list) if (c != null) c.enabled = true; }

        /// <summary>Call when one of our screens used [Esc] to close itself, so the team's pause menu (which reads the
        /// same key press) is shut again instead of popping up over the game.</summary>
        public static void SwallowEscape() { EscGuard.Arm(); }

        public static Camera CineCam(string name = "StoryCamera")
        {
            var g = new GameObject(name); var cam = g.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f; cam.depth = 50; cam.fieldOfView = 55f;
            var d = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            if (d != null) { d.renderPostProcessing = true; d.stopNaN = true; }
            g.AddComponent<AudioListener>().enabled = false;
            return cam;
        }

        // ---------------- the shadow figure (just a dark, still silhouette - never attacks) ----------------
        public static GameObject Figure(Vector3 at, Vector3 lookAt)
        {
            var root = new GameObject("ShadowFigure");
            root.transform.position = at;
            var dir = lookAt - at; dir.y = 0f; if (dir.sqrMagnitude > 0.01f) root.transform.rotation = Quaternion.LookRotation(dir);
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            var m = sh != null ? new Material(sh) : null; if (m != null) m.SetColor("_BaseColor", new Color(0.01f, 0.01f, 0.012f));
            void Part(PrimitiveType t, Vector3 p, Vector3 s, Vector3 rot)
            {
                var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false); g.transform.localPosition = p; g.transform.localScale = s; g.transform.localRotation = Quaternion.Euler(rot);
                var r = g.GetComponent<Renderer>(); if (m != null) r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Part(PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.55f, 0.85f, 0.4f), Vector3.zero);      // long coat
            Part(PrimitiveType.Sphere, new Vector3(0f, 1.85f, 0f), new Vector3(0.3f, 0.36f, 0.3f), Vector3.zero);        // head
            Part(PrimitiveType.Cylinder, new Vector3(0f, 1.95f, 0f), new Vector3(0.42f, 0.03f, 0.42f), Vector3.zero);    // hat brim
            Part(PrimitiveType.Capsule, new Vector3(-0.32f, 1.05f, 0f), new Vector3(0.14f, 0.45f, 0.14f), new Vector3(0f, 0f, 8f));
            Part(PrimitiveType.Capsule, new Vector3(0.32f, 1.05f, 0f), new Vector3(0.14f, 0.45f, 0.14f), new Vector3(0f, 0f, -8f));
            return root;
        }

        public static void SetVisible(GameObject go, bool on) { if (go == null) return; foreach (var r in go.GetComponentsInChildren<Renderer>()) r.enabled = on; }

        // ---------------- generated sounds ----------------
        const int SR = 22050;
        static readonly Dictionary<string, AudioClip> _cache = new();

        static AudioClip Make(string name, float seconds, System.Func<float, System.Random, float> f)
        {
            if (_cache.TryGetValue(name, out var c) && c != null) return c;
            int n = Mathf.Max(1, (int)(seconds * SR)); var d = new float[n]; var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)SR, rng), -1f, 1f);
            c = AudioClip.Create(name, n, 1, SR, false); c.SetData(d, 0); _cache[name] = c; return c;
        }

        /// <summary>Breathing loop: in (1 s) / out (1.2 s), filtered noise.</summary>
        public static AudioClip Breath() { float lp = 0f, lp2 = 0f; return Make("Breath", 2.2f, (t, r) => { float w = (float)r.NextDouble() * 2f - 1f; lp += 0.25f * (w - lp); lp2 += 0.05f * (lp - lp2); float hp = lp - lp2; float env = t < 1f ? Mathf.Sin(t / 1f * Mathf.PI) * 0.7f : Mathf.Sin((t - 1f) / 1.2f * Mathf.PI); return hp * env * 2.2f; }); }

        /// <summary>Generator pull-cord: a rising rasp.</summary>
        public static AudioClip Cord() { float lp = 0f; return Make("Cord", 0.45f, (t, r) => { float w = (float)r.NextDouble() * 2f - 1f; lp += 0.3f * (w - lp); float rasp = Mathf.Sin(2f * Mathf.PI * (180f + t * 900f) * t) * 0.3f; return (lp * 0.6f + rasp) * Mathf.Sin(t / 0.45f * Mathf.PI); }); }

        /// <summary>An engine cough (one failed / one good start).</summary>
        public static AudioClip Cough(bool good)
        {
            float lp = 0f;
            return Make(good ? "CoughGood" : "Cough", good ? 1.4f : 0.6f, (t, r) =>
            {
                float w = (float)r.NextDouble() * 2f - 1f; lp += 0.08f * (w - lp);
                float rate = good ? Mathf.Lerp(6f, 26f, Mathf.Clamp01(t / 1.2f)) : 7f;
                float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * rate * t)), 6f);
                float body = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.6f + lp * 2.5f;
                float env = good ? Mathf.Clamp01(t * 4f) : Mathf.Clamp01(1f - t / 0.6f);
                return body * pulse * env * 0.9f;
            });
        }

        /// <summary>Generator dying: slowing pulses.</summary>
        public static AudioClip Sputter() { float lp = 0f; return Make("Sputter", 1.6f, (t, r) => { float w = (float)r.NextDouble() * 2f - 1f; lp += 0.08f * (w - lp); float rate = Mathf.Lerp(24f, 3f, t / 1.6f); float p = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * rate * t)), 6f); return (Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.5f + lp * 2.5f) * p * (1f - t / 1.6f); }); }

        /// <summary>Steam / flare hiss (loopable).</summary>
        public static AudioClip Hiss(string name = "Hiss") { float lp = 0f; return Make(name, 2f, (t, r) => { float w = (float)r.NextDouble() * 2f - 1f; lp += 0.6f * (w - lp); return (w - lp) * 0.5f * (0.85f + 0.15f * Mathf.Sin(t * 13f)); }); }

        /// <summary>Radio static (loopable).</summary>
        public static AudioClip Static() { float lp = 0f; return Make("Static", 2f, (t, r) => { float w = (float)r.NextDouble() * 2f - 1f; lp += 0.4f * (w - lp); float crackle = r.NextDouble() < 0.002 ? 0.8f : 0f; return lp * 0.4f + crackle * w; }); }

        /// <summary>Alarm beeps (loopable).</summary>
        public static AudioClip Alarm() => Make("Alarm", 1f, (t, r) => t % 0.5f < 0.22f ? Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 880f * t)) * 0.18f : 0f);

        /// <summary>Electric buzz (loopable) for a dying torch.</summary>
        public static AudioClip Buzz() => Make("Buzz", 1f, (t, r) => (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 120f * t)) * 0.12f + ((float)r.NextDouble() - 0.5f) * 0.05f) * (r.NextDouble() < 0.97 ? 1f : 0f));

        /// <summary>Rumble of sliding rocks.</summary>
        public static AudioClip Rumble() { float lp = 0f; return Make("Rumble", 2.2f, (t, r) => { float w = (float)r.NextDouble() * 2f - 1f; lp += 0.015f * (w - lp); return lp * 9f * Mathf.Sin(t / 2.2f * Mathf.PI); }); }

        public static AudioSource Loop(GameObject host, AudioClip clip, float vol, bool spatial = false)
        {
            var s = host.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.volume = vol; s.spatialBlend = spatial ? 1f : 0f;
            if (spatial) { s.minDistance = 2f; s.maxDistance = 30f; }
            s.Play(); return s;
        }
        public static void OneShotAt(AudioClip clip, Vector3 at, float vol)
        {
            if (clip == null) return;
            var g = new GameObject("OneShot"); g.transform.position = at;
            var s = g.AddComponent<AudioSource>(); s.clip = clip; s.volume = vol; s.spatialBlend = 1f; s.minDistance = 3f; s.maxDistance = 60f; s.Play();
            Object.Destroy(g, clip.length + 0.2f);
        }
        public static void Play2D(AudioClip clip, float vol) { if (clip != null) OneShotAt2D(clip, vol); }
        static void OneShotAt2D(AudioClip clip, float vol)
        {
            var g = new GameObject("OneShot2D"); var s = g.AddComponent<AudioSource>(); s.clip = clip; s.volume = vol; s.spatialBlend = 0f; s.Play();
            Object.Destroy(g, clip.length + 0.2f);
        }

        public static Material Unlit(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit"); if (sh == null) return null;
            var m = new Material(sh); m.SetColor("_BaseColor", c); return m;
        }
        public static Material Lit(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit"); if (sh == null) return null;
            var m = new Material(sh); m.SetColor("_BaseColor", c); return m;
        }


        // ---------------- recorded sounds (ElevenLabs, Resources/MadushaSfx) ----------------
        static readonly Dictionary<string, AudioClip> _sfx = new();
        public static AudioClip Sfx(string name)
        {
            if (_sfx.TryGetValue(name, out var c) && c != null) return c;
            c = Resources.Load<AudioClip>("MadushaSfx/" + name); _sfx[name] = c; return c;
        }

        // ---------------- props modelled in Blender (Resources/MadushaWorld/TowerProps) ----------------
        public static GameObject Prop(string name, Vector3 at, Quaternion rot, Transform parent = null, bool collide = true)
        {
            var src = Resources.Load<GameObject>("MadushaWorld/TowerProps/" + name);
            if (src == null) return null;
            var go = Object.Instantiate(src, at, rot, parent); go.name = name;
            if (collide)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; }
            return go;
        }

        public static bool Ground(Vector3 near, out Vector3 point, out Vector3 normal, float up = 30f)
        {
            point = near; normal = Vector3.up;
            if (!Physics.Raycast(near + Vector3.up * up, Vector3.down, out var g, up * 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            point = g.point; normal = g.normal; return true;
        }

        // ---------------- lightning bolt ----------------
        static Material _boltMat;
        public static void Bolt(Vector3 ground, float height = 70f)
        {
            if (_boltMat == null) _boltMat = Unlit(new Color(2.2f, 2.3f, 3f));
            var g = new GameObject("LightningBolt");
            var lr = g.AddComponent<LineRenderer>(); lr.material = _boltMat; lr.useWorldSpace = true;
            lr.widthMultiplier = 0.45f; lr.numCapVertices = 2; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            const int n = 16; lr.positionCount = n; var top = ground + Vector3.up * height + new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
            for (int i = 0; i < n; i++)
            {
                float k = i / (n - 1f); var p = Vector3.Lerp(top, ground, k);
                if (i > 0 && i < n - 1) p += new Vector3(Random.Range(-2.2f, 2.2f), 0f, Random.Range(-2.2f, 2.2f)) * (1f - k * 0.6f);
                lr.SetPosition(i, p);
            }
            var l = new GameObject("BoltLight").AddComponent<Light>(); l.transform.SetParent(g.transform); l.transform.position = ground + Vector3.up * 3f;
            l.type = LightType.Point; l.range = 45f; l.intensity = 40f; l.color = new Color(0.8f, 0.85f, 1f); l.shadows = LightShadows.None;
            g.AddComponent<Fader>();
        }
        class Fader : MonoBehaviour
        {
            float _t; LineRenderer _lr; Light _l;
            void Start() { _lr = GetComponent<LineRenderer>(); _l = GetComponentInChildren<Light>(); }
            void Update()
            {
                _t += Time.deltaTime; bool on = _t < 0.08f || (_t > 0.14f && _t < 0.26f);
                if (_lr) _lr.enabled = on; if (_l) _l.enabled = on;
                if (_t > 0.35f) Destroy(gameObject);
            }
        }

        // ---------------- glowing eyes: a white-hot core in a soft red halo, always facing the camera ----------------
        static Material _eyeMat; static Mesh _eyeQuad;
        public static Renderer EyeGlow(Transform parent, Vector3 localPos, float size)
        {
            if (_eyeMat == null)
            {
                const int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = x / (n - 1f) * 2f - 1f, dy = y / (n - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f);
                    float inner = Mathf.Pow(Mathf.Clamp01(1f - r / 0.32f), 2f);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r / 0.09f), 1.4f);
                    var c = new Color(0.8f, 0.03f, 0.01f) * halo * 0.9f + new Color(1f, 0.18f, 0.05f) * inner + new Color(1f, 0.92f, 0.82f) * core;
                    float a = Mathf.Clamp01(Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                    var o = a > 0.001f ? c / a : Color.black;
                    px[y * n + x] = new Color32((byte)(Mathf.Clamp01(o.r) * 255), (byte)(Mathf.Clamp01(o.g) * 255), (byte)(Mathf.Clamp01(o.b) * 255), (byte)(a * 255));
                }
                tex.SetPixels32(px); tex.Apply();
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) return null;
                var m = new Material(sh) { name = "EyeGlow" };
                m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(1.7f, 1.7f, 1.7f, 1f));
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_Cull", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3100;
                _eyeMat = m;
                _eyeQuad = new Mesh { name = "EyeQuad" };
                _eyeQuad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                _eyeQuad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                _eyeQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                _eyeQuad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                _eyeQuad.RecalculateBounds();
            }
            var g = new GameObject("EyeGlow");
            g.transform.SetParent(parent, false); g.transform.localPosition = localPos;
            var ls = parent != null ? parent.lossyScale : Vector3.one;
            float sx = Mathf.Abs(ls.x) > 1e-4f ? Mathf.Abs(ls.x) : 1f, sy = Mathf.Abs(ls.y) > 1e-4f ? Mathf.Abs(ls.y) : 1f;
            g.transform.localScale = new Vector3(size * 1.5f / sx, size / sy, 1f);          // a little wider than tall
            g.AddComponent<MeshFilter>().sharedMesh = _eyeQuad;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = _eyeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            g.AddComponent<FaceCamera>();
            return mr;
        }

        class FaceCamera : MonoBehaviour
        {
            void LateUpdate() { var c = Camera.main; if (c != null) transform.rotation = c.transform.rotation; }
        }

        // ---------------- fire (hurts if you walk into it) ----------------
        static Material _fireMat; static Texture2D _soft;
        static Material FireMat()
        {
            if (_fireMat != null) return _fireMat;
            if (_soft == null)
            {
                const int n = 64; _soft = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    { float dx = x / (n - 1f) * 2f - 1f, dy = y / (n - 1f) * 2f - 1f; float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255)); }
                _soft.SetPixels32(px); _soft.Apply();
            }
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            var m = new Material(sh);
            m.SetTexture("_BaseMap", _soft); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
            _fireMat = m; return m;
        }

        public static GameObject Fire(Vector3 at, float radius, float seconds = 0f, float dps = 12f)
        {
            var g = new GameObject("Fire"); g.transform.position = at;
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f * radius, 1.1f * radius); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 300;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.12f, 0.9f), new Color(1f, 0.25f, 0.05f, 0.7f));
            main.gravityModifier = -0.25f;
            var em = ps.emission; em.rateOverTime = 45f * radius;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius * 0.7f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 0.5f), new GradientColorKey(new Color(0.2f, 0.2f, 0.2f), 1f) },
                                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 0.1f));
            var r = g.GetComponent<ParticleSystemRenderer>(); var fm = FireMat(); if (fm != null) r.sharedMaterial = fm;
            ps.Play();
            var l = new GameObject("FireLight").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = Vector3.up * 1f;
            l.type = LightType.Point; l.color = new Color(1f, 0.5f, 0.15f); l.range = 6f + radius * 3f; l.intensity = 3f; l.shadows = LightShadows.None;
            var crackle = AudioLibrary.Load("Ambient/amb_campfire_crackle");
            if (crackle != null) { var a = Loop(g, crackle, 0.9f, true); a.maxDistance = 25f; }
            var z = g.AddComponent<FireZone>(); z.radius = radius; z.dps = dps;
            if (seconds > 0f) Object.Destroy(g, seconds);
            return g;
        }
        class FireZone : MonoBehaviour
        {
            public float radius = 1.5f, dps = 12f; Light _l; float _msg; Transform _p;
            void Start() { _l = GetComponentInChildren<Light>(); var f = Object.FindAnyObjectByType<FirstPersonController>(); _p = f != null ? f.transform : null; }
            void Update()
            {
                if (_l) _l.intensity = 2.5f + Mathf.PerlinNoise(Time.time * 7f, transform.position.x) * 2.5f;
                SurvivalFX.Warmth = Mathf.Max(SurvivalFX.Warmth, _p != null && (_p.position - transform.position).sqrMagnitude < (radius + 4f) * (radius + 4f) ? 0.5f : 0f);
                if (_p == null) return;
                var d = _p.position - transform.position; d.y = 0f;
                if (d.magnitude > radius + 0.35f || Mathf.Abs(_p.position.y - transform.position.y) > 2.5f) return;
                var s = Stats(); if (s == null || s.IsDead) return;
                s.TakeDamage(dps * Time.deltaTime);
                if (Time.time > _msg) { _msg = Time.time + 1.2f; MadushaScreenFX.I.HurtFlash(); MadushaScreenFX.I.Message("You're burning! Get out of the fire!", 1.2f); }
            }
        }

        public static bool Exposed(Vector3 head) => !Physics.Raycast(head, Vector3.up, 25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        public static PlayerStats Stats() => Object.FindAnyObjectByType<PlayerStats>();
        public static void Hurt(float dmg)
        {
            var s = Stats(); if (s == null || s.IsDead) return;
            s.TakeDamage(dmg);
            MadushaScreenFX.I.HurtFlash();
        }
    }

    /// <summary>Closes the team's pause menu if it opened on the same [Esc] that closed one of our screens.</summary>
    public class EscGuard : MonoBehaviour
    {
        static EscGuard _i; int _until;
        static readonly System.Reflection.FieldInfo Paused = typeof(Gamora.UI.GameFlowOverlay).GetField("_isPaused", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        public static void Arm()
        {
            if (_i == null) { var g = new GameObject("EscGuard"); DontDestroyOnLoad(g); _i = g.AddComponent<EscGuard>(); }
            _i._until = Time.frameCount + 2;
        }
        void LateUpdate()
        {
            if (Time.frameCount > _until) return;
            var o = FindAnyObjectByType<Gamora.UI.GameFlowOverlay>();
            if (o != null && Paused != null && (bool)Paused.GetValue(o))
            {
                o.TogglePause(false);
                // our screen just closed - keep the cursor the way the game wants it
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            }
        }
    }
}
