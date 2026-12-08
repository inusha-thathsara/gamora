using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Makes a flat water surface feel alive: a generated ripple normal map that drifts and wobbles,
    /// glossy reflections, and much rougher ripples while it rains (JungleRain sets LiveWater.Rain).
    /// Put it on a water object (MeshRenderer, URP Lit material). The object must NOT be Static.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class LiveWater : MonoBehaviour
    {
        /// <summary>0 = calm, 1 = heavy rain.</summary>
        public static float Rain;
        [Tooltip("Ripples per metre.")] public float ripplesPerMetre = 0.3f;
        public Vector2 flow = new Vector2(0.015f, 0.009f);
        public float calmBump = 0.18f, rainBump = 0.5f;
        [Tooltip("Turn off sky reflections (for water inside the cave).")] public bool noSkyReflection;
        [Tooltip("Render animated translucent caustic veins (underground cave spring).")] public bool isCavePool;
        [Range(0f, 1f)] public float smoothness = 0.88f;
        [Tooltip("Tint the water with 'tint' (used for the sea skins and the cave pool).")] public bool useTint;
        public Color tint = new Color(0.05f, 0.27f, 0.32f, 0.9f);

        Material _m; Vector2 _off, _bumpOff; float _bumpPhase;
        static Texture2D _normal, _caustic;

        void Start()
        {
            var mf = GetComponent<MeshFilter>();
            var mesh = mf.mesh;                           // runtime copy: give it world-space UVs so ripples have the same size everywhere
            var v = mesh.vertices; var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++) { var w = transform.TransformPoint(v[i]); uv[i] = new Vector2(w.x, w.z) * ripplesPerMetre; }
            mesh.uv = uv;

            _m = GetComponent<MeshRenderer>().material;   // runtime copy of the material
            if (_normal == null) _normal = MakeNormal(256);
            if (_m.HasProperty("_BumpMap")) { _m.SetTexture("_BumpMap", _normal); _m.EnableKeyword("_NORMALMAP"); }
            if (isCavePool)
            {
                if (_caustic == null) _caustic = MakeCausticMap(256);
                if (_m.HasProperty("_BaseMap")) _m.SetTexture("_BaseMap", _caustic);
            }
            if (_m.HasProperty("_Smoothness")) _m.SetFloat("_Smoothness", smoothness);
            if (useTint && _m.HasProperty("_BaseColor")) _m.SetColor("_BaseColor", tint);
            if (noSkyReflection && _m.HasProperty("_EnvironmentReflections"))
            { _m.SetFloat("_EnvironmentReflections", 0f); _m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            _bumpPhase = Random.Range(0f, 10f);
        }

        void Update()
        {
            if (_m == null) return;
            float speed = 1f + Rain * 3f;
            _off += flow * speed * Time.deltaTime;
            _bumpOff += new Vector2(-flow.y * 1.15f, flow.x * 0.9f) * speed * Time.deltaTime;
            var wobble = new Vector2(Mathf.Sin(Time.time * 0.37f), Mathf.Cos(Time.time * 0.29f)) * 0.015f;
            if (_m.HasProperty("_BaseMap")) _m.SetTextureOffset("_BaseMap", _off + wobble);
            if (_m.HasProperty("_BumpMap")) _m.SetTextureOffset("_BumpMap", _bumpOff - wobble * 0.7f);
            if (_m.HasProperty("_BumpScale"))
                _m.SetFloat("_BumpScale", Mathf.Lerp(calmBump, rainBump, Rain) * (0.8f + 0.2f * Mathf.Sin(Time.time * (1.3f + Rain * 6f) + _bumpPhase)));
        }

        /// <summary>Tileable soft underwater caustic veins for translucent cave pool water.</summary>
        static Texture2D MakeCausticMap(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, false) { name = "CaveCaustics", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                float v = y / (float)n;
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n;
                    float w1 = Mathf.Sin(2f * Mathf.PI * (2f * u + 3f * v) + 0.4f);
                    float w2 = Mathf.Sin(2f * Mathf.PI * (-3f * u + 2f * v) + 1.9f);
                    float w3 = Mathf.Sin(2f * Mathf.PI * (4f * u - 1f * v) + 3.1f);
                    float ridge = 1f - Mathf.Abs(w1 * 0.45f + w2 * 0.35f + w3 * 0.20f);
                    float vein = Mathf.Pow(Mathf.Clamp01(ridge), 3.6f);
                    byte r = (byte)Mathf.Lerp(110f, 235f, vein);
                    byte g = (byte)Mathf.Lerp(175f, 255f, vein);
                    byte b = (byte)Mathf.Lerp(185f, 255f, vein);
                    px[y * n + x] = new Color32(r, g, b, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Tileable ripple normal map made from waves with whole-number frequencies.</summary>
        static Texture2D MakeNormal(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "WaterRipples", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            int[,] f = { { 1, 2 }, { 3, -1 }, { -2, 3 }, { 5, 2 }, { -4, -5 }, { 7, -3 }, { 2, 9 }, { -9, 4 } };
            float[] a = { 0.05f, 0.04f, 0.035f, 0.02f, 0.018f, 0.012f, 0.01f, 0.008f };
            float[] ph = { 0.3f, 1.7f, 2.9f, 4.1f, 0.9f, 5.3f, 2.2f, 3.7f };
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
                    var nn = new Vector3(-dx * 0.3f, -dy * 0.3f, 1f).normalized;   // gentle slopes = calm, glassy water
                    px[y * n + x] = new Color32((byte)((nn.x * 0.5f + 0.5f) * 255), (byte)((nn.y * 0.5f + 0.5f) * 255), (byte)((nn.z * 0.5f + 0.5f) * 255), 255);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return tex;
        }
    }
}
