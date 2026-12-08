using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Calm, dark, glassy water: a gentle generated ripple normal map that slowly drifts, deep murky colour,
    /// soft highlights from the moon / torch (no bright sky blotches), and stronger ripples while it rains
    /// (JungleRain sets LiveWater.Rain). Put it on a water object. The object must NOT be Static.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class LiveWater : MonoBehaviour
    {
        /// <summary>0 = calm, 1 = heavy rain.</summary>
        public static float Rain;
        [Tooltip("Ripples per metre (smaller = bigger, slower waves).")] public float waveScale = 0.12f;
        public Vector2 drift = new Vector2(0.006f, 0.004f);
        public float calmStrength = 0.12f, rainStrength = 0.45f;
        [Range(0f, 1f)] public float gloss = 0.93f;
        public Color deepColor = new Color(0.025f, 0.045f, 0.035f);
        [Tooltip("Reflect the sky? Off looks much more natural for ponds and cave pools.")] public bool skyReflections;

        Material _m; Vector2 _off; float _phase;
        static Texture2D _normal;

        void Start()
        {
            var mf = GetComponent<MeshFilter>();
            var mesh = mf.mesh;                           // runtime copy: world-space UVs so ripples have the same size everywhere
            var v = mesh.vertices; var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++) { var w = transform.TransformPoint(v[i]); uv[i] = new Vector2(w.x, w.z) * waveScale; }
            mesh.uv = uv;
            mesh.RecalculateTangents();

            _m = GetComponent<MeshRenderer>().material;   // runtime copy of the material
            if (_normal == null) _normal = MakeNormal(256);
            if (_m.HasProperty("_BumpMap")) { _m.SetTexture("_BumpMap", _normal); _m.EnableKeyword("_NORMALMAP"); }
            if (_m.HasProperty("_BaseColor")) _m.SetColor("_BaseColor", deepColor);
            if (_m.HasProperty("_Smoothness")) _m.SetFloat("_Smoothness", gloss);
            if (_m.HasProperty("_Metallic")) _m.SetFloat("_Metallic", 0f);
            if (!skyReflections && _m.HasProperty("_EnvironmentReflections"))
            { _m.SetFloat("_EnvironmentReflections", 0f); _m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            _phase = Random.Range(0f, 10f);
        }

        void Update()
        {
            if (_m == null) return;
            _off += drift * (1f + Rain * 3f) * Time.deltaTime;
            var sway = new Vector2(Mathf.Sin(Time.time * 0.21f + _phase), Mathf.Cos(Time.time * 0.17f + _phase)) * 0.01f;
            if (_m.HasProperty("_BaseMap")) _m.SetTextureOffset("_BaseMap", _off + sway);
            if (_m.HasProperty("_BumpScale"))
                _m.SetFloat("_BumpScale", Mathf.Lerp(calmStrength, rainStrength, Rain) * (0.85f + 0.15f * Mathf.Sin(Time.time * (0.9f + Rain * 5f) + _phase)));
        }

        /// <summary>Tileable, soft ripple normal map (long gentle waves + a little fine detail).</summary>
        static Texture2D MakeNormal(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "WaterRipples", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            int[,] f = { { 1, 1 }, { 2, -1 }, { -1, 2 }, { 3, 1 }, { -2, -3 }, { 4, -2 } };
            float[] a = { 0.05f, 0.035f, 0.03f, 0.015f, 0.012f, 0.008f };
            float[] ph = { 0.3f, 1.7f, 2.9f, 4.1f, 0.9f, 5.3f };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, w = y / (float)n, dx = 0, dy = 0;
                    for (int k = 0; k < a.Length; k++)
                    {
                        float c = Mathf.Cos(2f * Mathf.PI * (f[k, 0] * u + f[k, 1] * w) + ph[k]) * 2f * Mathf.PI * a[k];
                        dx += c * f[k, 0]; dy += c * f[k, 1];
                    }
                    var nn = new Vector3(-dx * 0.25f, -dy * 0.25f, 1f).normalized;
                    px[y * n + x] = new Color32((byte)((nn.x * 0.5f + 0.5f) * 255), (byte)((nn.y * 0.5f + 0.5f) * 255), (byte)((nn.z * 0.5f + 0.5f) * 255), 255);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return tex;
        }
    }
}
