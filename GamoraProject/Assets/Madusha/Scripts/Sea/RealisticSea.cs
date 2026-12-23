using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Madusha
{
    /// <summary>One look of the sky: colours, clouds, fog and the light that comes from it.</summary>
    [System.Serializable]
    public struct SkyLook
    {
        public Color zenith, horizon, sun, cloudLit, cloudDark; public float sunGlow, disc, coverage, softness, scale, speed, clouds, fogDensity, ambient;
        public static SkyLook Day => new()
        {
            zenith = new Color(0.085f, 0.235f, 0.56f), horizon = new Color(0.60f, 0.73f, 0.80f), sun = new Color(1f, 0.86f, 0.66f), sunGlow = 1.1f, disc = 1f,
            cloudLit = new Color(1.02f, 0.99f, 0.95f), cloudDark = new Color(0.50f, 0.56f, 0.65f), coverage = 0.535f, softness = 0.17f, scale = 0.085f, speed = 0.0022f, clouds = 0.94f,
            fogDensity = 0.0029f, ambient = 1f
        };
        public static SkyLook Storm => new()
        {
            zenith = new Color(0.024f, 0.034f, 0.054f), horizon = new Color(0.080f, 0.105f, 0.138f), sun = new Color(0.42f, 0.55f, 0.78f), sunGlow = 0.05f, disc = 0f,
            cloudLit = new Color(0.140f, 0.170f, 0.215f), cloudDark = new Color(0.028f, 0.037f, 0.053f), coverage = 0.72f, softness = 0.34f, scale = 0.12f, speed = 0.012f, clouds = 1f,
            fogDensity = 0.0150f, ambient = 2.0f
        };
    }

    /// <summary>
    /// The sea and the sky of the beach. Replaces the flat low-poly ocean while playing (the team's object stays in the scene,
    /// only its renderer is switched off). The water mesh follows the camera and gets finer close to it.
    /// </summary>
    public sealed class RealisticSea : MonoBehaviour
    {
        public static RealisticSea I { get; private set; }
        public static bool Active => I != null;
        BeachRealismSet _set; Mesh _mesh; Transform _water; ReflectionProbe _probe; float _flash; Vector3 _flashDir = Vector3.forward; SkyLook _look;

        public void Init(BeachRealismSet set)
        {
            I = this; _set = set;
            var old = GameObject.Find("LowPolyOcean");
            if (old != null)
            {
                foreach (var skin in FindObjectsByType<GroundSkin>()) if (skin.targetPath == old.name) skin.gameObject.SetActive(false);
                if (old.TryGetComponent<Gamora.World.OceanWaveAnimator>(out var anim)) anim.enabled = false;
                if (old.TryGetComponent<MeshRenderer>(out var r)) r.enabled = false;
            }
            SeaWaves.Begin(set.seaLevel, set.shoreMap, set.shoreRect, set.noise);

            _mesh = BuildMesh();
            var go = new GameObject("Sea (realistic)"); go.transform.SetParent(transform, true); _water = go.transform;
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = set.sea; mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // wet sand, metal and lanterns reflect the same sky
            var pg = new GameObject("Sky Reflection"); pg.transform.SetParent(transform, true); pg.transform.position = new Vector3(0f, 6f, 0f);
            _probe = pg.AddComponent<ReflectionProbe>(); _probe.mode = ReflectionProbeMode.Realtime; _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing; _probe.cullingMask = 0; _probe.resolution = 128; _probe.size = Vector3.one * 2000f; _probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            _probe.nearClipPlane = 0.3f; _probe.farClipPlane = 50f;

            RenderSettings.skybox = set.sky;
            Shader.SetGlobalVector("_GamoraWind", new Vector4(0.45f, 0.89f, 1f, 1f));
            ApplySky(SkyLook.Day);
            LateUpdate();
        }

        public void ApplySky(SkyLook k)
        {
            _look = k;
            Shader.SetGlobalTexture("_SkyNoise", _set.noise);
            Shader.SetGlobalVector("_SkyZenith", k.zenith.linear); Shader.SetGlobalVector("_SkyHorizon", k.horizon.linear);
            Shader.SetGlobalVector("_SkySunColor", k.sun.linear * k.sunGlow); Shader.SetGlobalVector("_SkyCloudLit", k.cloudLit.linear); Shader.SetGlobalVector("_SkyCloudDark", k.cloudDark.linear);
            Shader.SetGlobalVector("_SkyCloud", new Vector4(k.coverage, k.softness, k.scale, k.speed));
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = k.horizon; RenderSettings.fogDensity = k.fogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(k.zenith, k.horizon, 0.55f) * k.ambient * 1.15f;
            RenderSettings.ambientEquatorColor = Color.Lerp(k.horizon, k.cloudDark, 0.35f) * k.ambient * 0.9f;
            RenderSettings.ambientGroundColor = Color.Lerp(k.horizon, new Color(0.45f, 0.38f, 0.28f), 0.6f) * k.ambient * 0.5f;
            Sun(); Shader.SetGlobalVector("_SkyExtra", new Vector4(k.disc, 0f, k.clouds, Time.time));
            _probe.RenderProbe();
        }

        /// <summary>Lightning: lights up the clouds in one direction for a moment.</summary>
        public void Flash(float strength, Vector3 towards) { _flash = strength; _flashDir = towards.normalized; }

        void Sun()
        {
            var s = RenderSettings.sun; if (s == null) foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) { s = l; RenderSettings.sun = l; break; }
            Shader.SetGlobalVector("_SkySunDir", s != null ? -s.transform.forward : new Vector3(0.3f, 0.7f, 0.4f).normalized);
        }

        void LateUpdate()
        {
            SeaWaves.Push();
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * (2.5f + _flash * 5f));
            float flicker = _flash * (0.7f + 0.3f * Mathf.Sin(Time.time * 70f));
            Shader.SetGlobalVector("_SkyExtra", new Vector4(_look.disc, flicker, _look.clouds, Time.time)); Shader.SetGlobalVector("_SkyFlashDir", _flashDir);
            var cam = Camera.main; if (cam == null || _water == null) return;
            var p = cam.transform.position;
            _water.position = new Vector3(p.x, SeaWaves.Level, p.z);
        }

        /// <summary>Rings around the camera: 0.35 m apart next to you, wider and wider towards the horizon. uv.x = size of the gap here.</summary>
        static Mesh BuildMesh()
        {
            const int Around = 168; const float Far = 900f;
            var radii = new List<float> { 0f }; float r = 0.5f; while (r < Far) { radii.Add(r); r += Mathf.Max(0.35f, r * 0.036f); } radii.Add(Far);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < radii.Count; i++)
                for (int k = 0; k < Around; k++)
                {
                    float a = (k + (i & 1) * 0.5f) / Around * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Sin(a) * radii[i], 0f, Mathf.Cos(a) * radii[i]));
                    uv.Add(new Vector2(Mathf.Max(0.35f, radii[i] * 0.0374f), 0f));
                }
            for (int i = 0; i < radii.Count - 1; i++)
                for (int k = 0; k < Around; k++)
                {
                    int n = (k + 1) % Around, a = i * Around + k, b = i * Around + n, c = a + Around, d = b + Around;
                    if ((i & 1) == 0) { tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d); }
                    else { tri.Add(a); tri.Add(c); tri.Add(d); tri.Add(a); tri.Add(d); tri.Add(b); }
                }
            var m = new Mesh { name = "Sea rings", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.bounds = new Bounds(Vector3.zero, new Vector3(Far * 2f, 40f, Far * 2f));
            return m;
        }

        void OnDestroy() { if (I == this) I = null; if (_mesh != null) Destroy(_mesh); }
    }
}
