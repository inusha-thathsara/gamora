using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// The waves of the sea as plain maths. The water shader (GamoraSeaWaves.hlsl) draws exactly these waves and the ship,
    /// barrels and crates float on them, so what you see is what the physics feels. Change both together.
    /// </summary>
    public static class SeaWaves
    {
        public const int Count = 10;
        struct Wave { public float angle, length, height, phase; public bool storm; }
        // angle: degrees away from "straight onto the beach" (+Z). length and height in metres.
        static readonly Wave[] Set =
        {
            new() { angle = 6f,   length = 24f,  height = 0.170f, phase = 0.0f },
            new() { angle = -17f, length = 15f,  height = 0.110f, phase = 1.7f },
            new() { angle = 28f,  length = 9.5f, height = 0.060f, phase = 4.1f },
            new() { angle = -41f, length = 6.1f, height = 0.035f, phase = 2.6f },
            new() { angle = 63f,  length = 3.9f, height = 0.020f, phase = 5.2f },
            new() { angle = 9f,   length = 64f,  height = 1.55f,  phase = 0.6f, storm = true },
            new() { angle = -21f, length = 43f,  height = 1.00f,  phase = 3.3f, storm = true },
            new() { angle = 34f,  length = 29f,  height = 0.62f,  phase = 5.0f, storm = true },
            new() { angle = -48f, length = 19f,  height = 0.36f,  phase = 1.1f, storm = true },
            new() { angle = 71f,  length = 12.5f, height = 0.20f, phase = 2.2f, storm = true },
        };

        static readonly Vector4[] A = new Vector4[Count], B = new Vector4[Count];
        public static float Level { get; private set; }
        public static float Storm { get; private set; }
        public static float Now => Time.time;
        const float ShoreWave = 0.17f;

        // shoreline map (made by the beach builder): r = ground height above the sea, g = metres to the shoreline
        static Color[] _shore; static int _w, _h; static Vector4 _rect; static float[] _noise; static int _nw;

        static readonly int IdA = Shader.PropertyToID("_SeaWaveA"), IdB = Shader.PropertyToID("_SeaWaveB"), IdState = Shader.PropertyToID("_SeaState"),
                            IdRect = Shader.PropertyToID("_SeaShoreRect"), IdShore = Shader.PropertyToID("_SeaShoreTex"), IdNoise = Shader.PropertyToID("_SeaNoise");

        public static void Begin(float level, Texture2D shore, Vector4 rect, Texture2D noise)
        {
            Level = level; _rect = rect;
            _shore = shore.GetPixels(); _w = shore.width; _h = shore.height;
            _nw = noise.width; var px = noise.GetPixels(); _noise = new float[px.Length]; for (int i = 0; i < px.Length; i++) _noise[i] = px[i].r;
            Shader.SetGlobalTexture(IdShore, shore); Shader.SetGlobalTexture(IdNoise, noise); Shader.SetGlobalVector(IdRect, rect);
            SetStorm(0f); Push();
        }

        /// <summary>0 = calm day, 1 = the storm of the prologue. 'heading' = where the big storm waves run to (default: straight onto the beach).</summary>
        public static void SetStorm(float k, Vector3? heading = null)
        {
            Storm = Mathf.Clamp01(k); float turn = heading.HasValue ? Mathf.Atan2(heading.Value.x, heading.Value.z) * Mathf.Rad2Deg : 0f;
            for (int i = 0; i < Count; i++)
            {
                var w = Set[i]; float a = (w.angle + (w.storm ? turn : 0f)) * Mathf.Deg2Rad, kk = Mathf.PI * 2f / w.length;
                float amp = w.storm ? w.height * Storm : w.height * (1f - 0.4f * Storm);
                A[i] = new Vector4(Mathf.Sin(a), Mathf.Cos(a), kk, amp);
                B[i] = new Vector4(Mathf.Sqrt(9.81f * kk), 0.8f, w.phase, Mathf.Max(0.8f, w.length * 0.12f));
            }
        }

        /// <summary>Sends the waves and the time to the shaders (once per frame).</summary>
        public static void Push()
        {
            Shader.SetGlobalVectorArray(IdA, A); Shader.SetGlobalVectorArray(IdB, B);
            Shader.SetGlobalVector(IdState, new Vector4(Level, Storm, Now, ShoreWave));
        }

        static Vector2 Shore(float x, float z)
        {
            if (_shore == null) return new Vector2(-12f, 80f);
            float u = (x - _rect.x) * _rect.z, v = (z - _rect.y) * _rect.w;
            float e = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
            float fx = Mathf.Clamp(u * _w - 0.5f, 0f, _w - 1.001f), fy = Mathf.Clamp(v * _h - 0.5f, 0f, _h - 1.001f);
            int x0 = (int)fx, y0 = (int)fy; fx -= x0; fy -= y0; int i = y0 * _w + x0;
            var c = Color.Lerp(Color.Lerp(_shore[i], _shore[i + 1], fx), Color.Lerp(_shore[i + _w], _shore[i + _w + 1], fx), fy);
            return Vector2.Lerp(new Vector2(c.r, c.g), new Vector2(-12f, 80f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.96f, 1f, e)));
        }

        static float Along(float x, float z)
        {
            if (_noise == null) return 0.5f;
            float u = x * 0.011f, v = z * 0.011f; u = (u - Mathf.Floor(u)) * _nw; v = (v - Mathf.Floor(v)) * _nw;
            return _noise[Mathf.Min((int)v, _nw - 1) * _nw + Mathf.Min((int)u, _nw - 1)];
        }

        static Vector3 Offset(float x, float z, float t)
        {
            var shore = Shore(x, z); float depth = Mathf.Max(0f, -shore.x); var o = Vector3.zero;
            for (int i = 0; i < Count; i++)
            {
                float amp = A[i].w; if (amp < 0.0005f) continue;
                amp *= Mathf.SmoothStep(0f, 1f, depth / B[i].w);
                float ph = A[i].z * (A[i].x * x + A[i].y * z) - B[i].x * t + B[i].z, c = Mathf.Cos(ph) * amp * B[i].y;
                o.y += amp * Mathf.Sin(ph); o.x += A[i].x * c; o.z += A[i].y * c;
            }
            float d = shore.y;
            if (d < 17f)
            {
                float n = (Along(x, z) - 0.5f) * 9f, run = 0.5f + 0.5f * Mathf.Sin(Mathf.PI * 2f * (d / 7f + t / 5.2f) + n);
                float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 3f, d)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17f, 6f, d));
                o.y += run * run * run * env * ShoreWave + 0.075f * Mathf.Sin(Mathf.PI * 2f * t / 5.2f + n) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 0f, d));
            }
            return o;
        }

        /// <summary>Height of the water surface (world Y) above a point.</summary>
        public static float Height(Vector3 p) => Height(p.x, p.z, Now);
        public static float Height(float x, float z, float t)
        {
            // the waves also push the water sideways: find which bit of water is above this point
            var o = Offset(x, z, t); o = Offset(x - o.x, z - o.z, t); o = Offset(x - o.x, z - o.z, t);
            return Level + o.y;
        }

        /// <summary>Ground height above the sea at this point (negative = water depth).</summary>
        public static float Ground(Vector3 p) => Shore(p.x, p.z).x;
    }
}
