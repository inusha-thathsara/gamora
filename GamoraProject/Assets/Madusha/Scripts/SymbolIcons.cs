using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Draws the lock symbols (Eye, Moon, Triangle, Sun, Cross, Wave) as white 2D sprites in code,
    /// so notes and on-screen hints can SHOW the symbols instead of only naming them.
    /// Tint them with the UI Image colour.
    /// </summary>
    public static class SymbolIcons
    {
        static readonly Dictionary<string, Sprite> _cache = new();
        const int N = 128;

        public static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_cache.TryGetValue(name, out var s) && s != null) return s;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Sym_" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f);
                    float d = Dist(name, p);                              // < 0 = ink
                    float a = Mathf.Clamp01(0.5f - d * N * 0.5f);         // 1-pixel soft edge
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _cache[name] = s;
            return s;
        }

        static float Dist(string name, Vector2 p)
        {
            const float w = 0.07f;   // stroke half-width
            switch (name)
            {
                case "Eye":
                {
                    float almond = Mathf.Max((p - new Vector2(0, 0.55f)).magnitude - 0.95f, (p - new Vector2(0, -0.55f)).magnitude - 0.95f);
                    float outline = Mathf.Abs(almond) - w;
                    float pupil = p.magnitude - 0.2f;
                    return Mathf.Min(outline, pupil);
                }
                case "Moon":
                {
                    float outer = p.magnitude - 0.7f;
                    float cut = (p - new Vector2(0.32f, 0.18f)).magnitude - 0.58f;
                    return Mathf.Max(outer, -cut);
                }
                case "Triangle":
                    return Tri(p + new Vector2(0, 0.12f), 0.78f);
                case "Sun":
                {
                    float d = p.magnitude - 0.3f;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        d = Mathf.Min(d, Seg(p, dir * 0.46f, dir * 0.82f) - w);
                    }
                    return d;
                }
                case "Cross":
                    return Mathf.Min(Seg(p, new Vector2(-0.6f, -0.6f), new Vector2(0.6f, 0.6f)), Seg(p, new Vector2(-0.6f, 0.6f), new Vector2(0.6f, -0.6f))) - w * 1.3f;
                case "Wave":
                {
                    if (Mathf.Abs(p.x) > 0.78f) return Mathf.Abs(p.x) - 0.78f + 0.02f;
                    float d1 = Mathf.Abs(p.y - 0.28f - 0.18f * Mathf.Sin(p.x * 7f)) * 0.75f;
                    float d2 = Mathf.Abs(p.y + 0.28f - 0.18f * Mathf.Sin(p.x * 7f)) * 0.75f;
                    return Mathf.Min(d1, d2) - w;
                }
                default:
                    return Mathf.Abs(p.magnitude - 0.6f) - w;
            }
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude;
        }

        // signed distance to an equilateral triangle (pointing up), r = size
        static float Tri(Vector2 p, float r)
        {
            const float k = 1.7320508f;
            p.x = Mathf.Abs(p.x) - r;
            p.y = p.y + r / k;
            if (p.x + k * p.y > 0f) p = new Vector2(p.x - k * p.y, -k * p.x - p.y) / 2f;
            p.x -= Mathf.Clamp(p.x, -2f * r, 0f);
            return -p.magnitude * Mathf.Sign(p.y);
        }

        /// <summary>Friendly name shown under an icon.</summary>
        public static string Label(string name) => name == "Triangle" ? "MOUNTAIN" : name.ToUpperInvariant();
    }
}
