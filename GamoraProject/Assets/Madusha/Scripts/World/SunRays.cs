using UnityEngine;
using UnityEngine.UI;

namespace Gamora.Madusha
{
    /// <summary>
    /// Cinematic sun rays for the ending: a warm glow and slowly turning light shafts sit on the sun's position on
    /// screen, with lens-flare ghosts along the line through the centre. Strength follows how directly the camera looks
    /// into the sun, and dims when something (the helicopter) passes in front of it.
    /// </summary>
    public class SunRays : MonoBehaviour
    {
        public Camera cam;
        [Range(0f, 1f)] public float strength;     // fade in from the ending
        public bool moon;                           // night version: a cold full moon, faint moonbeams through the clouds
        RawImage _disc; static Texture2D _moonTex;

        Canvas _canvas; RectTransform _root;
        RawImage _glow, _rays1, _rays2, _haze; RawImage[] _ghosts;
        static readonly float[] GhostAt = { 0.55f, 0.95f, 1.35f, 1.7f, 2.2f };
        static readonly float[] GhostSize = { 70f, 140f, 50f, 220f, 110f };
        static readonly Color[] GhostCol = { new Color(1f, 0.8f, 0.5f), new Color(0.6f, 1f, 0.8f), new Color(1f, 0.6f, 0.4f), new Color(0.6f, 0.7f, 1f), new Color(1f, 0.9f, 0.6f) };
        float _occl = 1f;
        static Texture2D _glowTex, _raysTex, _ringTex;

        public static SunRays Attach(Camera cam)
        {
            var r = cam.gameObject.AddComponent<SunRays>(); r.cam = cam; return r;
        }

        void Start()
        {
            _canvas = MadushaUI.MakeCanvas(transform, "SunRays", 460);
            _root = _canvas.GetComponent<RectTransform>();
            Color haze = moon ? new Color(0.55f, 0.65f, 1f, 0f) : new Color(1f, 0.75f, 0.5f, 0f);
            Color ray1 = moon ? new Color(0.75f, 0.82f, 1f, 0f) : new Color(1f, 0.88f, 0.65f, 0f);
            Color ray2 = moon ? new Color(0.6f, 0.7f, 1f, 0f) : new Color(1f, 0.8f, 0.55f, 0f);
            Color glow = moon ? new Color(0.85f, 0.9f, 1f, 0f) : new Color(1f, 0.92f, 0.75f, 0f);
            _haze = Img("Haze", Glow(), 2600f, haze);
            _rays1 = Img("Rays1", Rays(11), 2400f, ray1);
            _rays2 = Img("Rays2", Rays(37), 1800f, ray2);
            _glow = Img("Glow", Glow(), moon ? 520f : 700f, glow);
            if (moon) _disc = Img("Moon", Moon(), 135f, new Color(0.92f, 0.95f, 1f, 0f));
            _ghosts = new RawImage[GhostAt.Length];
            for (int i = 0; i < GhostAt.Length; i++) _ghosts[i] = Img("Ghost" + i, i % 2 == 0 ? Ring() : Glow(), GhostSize[i], new Color(GhostCol[i].r, GhostCol[i].g, GhostCol[i].b, 0f));
        }

        RawImage Img(string name, Texture tex, float size, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(_root, false);
            var ri = g.GetComponent<RawImage>(); ri.texture = tex; ri.color = c; ri.raycastTarget = false;
            var rt = ri.rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.sizeDelta = Vector2.one * size;
            return ri;
        }

        void LateUpdate()
        {
            if (cam == null || _root == null) return;
            var sun = RenderSettings.sun;
            Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;
            var ct = cam.transform;
            float facing = Vector3.Dot(ct.forward, toSun);
            var vp = cam.WorldToViewportPoint(ct.position + toSun * 1000f);
            float vis = vp.z > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.95f, facing)) : 0f;
            bool blocked = Physics.Raycast(ct.position, toSun, 900f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            _occl = Mathf.MoveTowards(_occl, blocked ? 0.35f : 1f, Time.deltaTime * 3f);
            float a = strength * vis;
            if (_disc != null)
            {
                bool onScreen = vp.z > 0f && vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f;
                var dc = _disc.color; dc.a = onScreen ? strength * Mathf.Lerp(0.55f, 1f, _occl) : 0f; _disc.color = dc;
            }
            float rayK = moon ? 0.16f : 1f;                                       // moonlight: soft beams, not a sunburst

            var size = _root.rect.size;
            var p = new Vector2(vp.x * size.x, vp.y * size.y);
            var centre = size * 0.5f;
            float pulse = 1f + Mathf.Sin(Time.time * 0.9f) * 0.04f;

            Place(_haze, p, a * (moon ? 0.12f : 0.35f), 1f);
            Place(_rays1, p, a * 0.55f * _occl * rayK, pulse);
            Place(_rays2, p, a * 0.4f * _occl * rayK, 1f / pulse);
            Place(_glow, p, a * 0.9f * Mathf.Lerp(0.5f, 1f, _occl) * (moon ? 0.45f : 1f), pulse);
            if (_disc != null) _disc.rectTransform.anchoredPosition = p;
            _rays1.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 2.2f);
            _rays2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Time.time * 1.4f + 17f);
            for (int i = 0; i < _ghosts.Length; i++)
                Place(_ghosts[i], Vector2.LerpUnclamped(p, centre, GhostAt[i]), a * (moon ? 0f : 0.22f) * _occl, 1f);
        }

        static void Place(RawImage ri, Vector2 at, float alpha, float scale)
        {
            ri.rectTransform.anchoredPosition = at;
            ri.rectTransform.localScale = Vector3.one * scale;
            var c = ri.color; c.a = Mathf.Clamp01(alpha); ri.color = c;
        }

        // ---------------- generated textures ----------------
        public static Texture2D GlowTexture() => Glow();
        static Texture2D Glow()
        {
            if (_glowTex != null) return _glowTex;
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float v = Mathf.Clamp01(1f - r); v = Mathf.Pow(v, 2.4f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(v * 255f));
            }
            t.SetPixels32(px); t.Apply(); return _glowTex = t;
        }

        static Texture2D Moon()
        {
            if (_moonTex != null) return _moonTex;
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            var rng = new System.Random(7);
            var craters = new Vector3[14];
            for (int i = 0; i < craters.Length; i++) craters[i] = new Vector3((float)rng.NextDouble() * 1.4f - 0.7f, (float)rng.NextDouble() * 1.4f - 0.7f, 0.05f + (float)rng.NextDouble() * 0.18f);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Clamp01((0.98f - r) / 0.03f);
                float shade = 0.86f + 0.14f * Mathf.PerlinNoise(dx * 3f + 10f, dy * 3f + 10f);
                foreach (var c in craters) { float cd = Mathf.Sqrt((dx - c.x) * (dx - c.x) + (dy - c.y) * (dy - c.y)); if (cd < c.z) shade -= 0.12f * (1f - cd / c.z); }
                shade *= 1f - 0.18f * Mathf.Pow(r, 3f);                                    // a little limb darkening
                byte v = (byte)(Mathf.Clamp01(shade) * 255f);
                px[y * N + x] = new Color32(v, v, (byte)Mathf.Min(255, v + 10), (byte)(edge * 255f));
            }
            t.SetPixels32(px); t.Apply(); return _moonTex = t;
        }

        static Texture2D Ring()
        {
            if (_ringTex != null) return _ringTex;
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float v = Mathf.Exp(-Mathf.Pow((r - 0.8f) / 0.08f, 2f)) * 0.9f + Mathf.Clamp01(1f - r) * 0.2f;
                px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(v) * 255f));
            }
            t.SetPixels32(px); t.Apply(); return _ringTex = t;
        }

        static Texture2D Rays(int seed)
        {
            if (seed == 11 && _raysTex != null) return _raysTex;
            const int N = 512, A = 720;
            var rng = new System.Random(seed);
            var raw = new float[A];
            for (int i = 0; i < A; i++) raw[i] = (float)rng.NextDouble();
            var shaft = new float[A];
            for (int i = 0; i < A; i++)                                   // soft angular streaks
            {
                float s = 0f; for (int k = -3; k <= 3; k++) s += raw[(i + k + A) % A];
                s /= 7f; shaft[i] = Mathf.Pow(Mathf.Clamp01((s - 0.38f) * 3.2f), 2f);
            }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) % 1f;
                float st = shaft[Mathf.Clamp((int)(ang * A), 0, A - 1)];
                float fall = Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f);
                float v = st * fall * Mathf.SmoothStep(0f, 1f, r / 0.06f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(v) * 255f));
            }
            t.SetPixels32(px); t.Apply();
            if (seed == 11) _raysTex = t;
            return t;
        }
    }
}
