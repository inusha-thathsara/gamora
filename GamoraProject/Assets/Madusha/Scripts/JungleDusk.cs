using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// "Story time" day -> night: the jungle is evening at the beach side and gets darker the deeper the
    /// player goes. After the fuse is taken it is full night (darker light, thicker fog, vines sway harder,
    /// glowing eyes brighter) -> leads into the night storm finale at the Army Camp.
    /// </summary>
    public class JungleDusk : MonoBehaviour
    {
        public Light sun;
        public Transform player;
        [Tooltip("World Z where the jungle starts (beach side) and where the cave mouth is.")]
        public float startZ = 10f, caveZ = 120f;
        [Range(0f, 1f)] public float darkestAtCave = 0.6f;   // how dark it gets by the cave mouth (1 = full night)
        public Color nightLightColor = new Color(0.35f, 0.42f, 0.75f);
        public Color nightFogColor = new Color(0.05f, 0.07f, 0.1f);
        public float nightLightScale = 0.18f, nightFogScale = 1.7f;

        float _sunI, _fogD, _ambI, _skyExp = -1f; Color _sunC, _fogC; Material _sky;
        VineSway[] _vines; GlowingEyes[] _eyes;
        float _night;
        /// <summary>Set by the rain: thicker fog in the storm (1 = normal).</summary>
        public static float ExtraFog = 1f;

        public float Night => _night;

        void Start()
        {
            if (sun == null) foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) { sun = l; break; }
            if (player == null) { var p = FindAnyObjectByType<Gamora.Player.PlayerStats>(); if (p) player = p.transform; }
            if (sun) { _sunI = sun.intensity; _sunC = sun.color; }
            _fogD = RenderSettings.fogDensity; _fogC = RenderSettings.fogColor; _ambI = RenderSettings.ambientIntensity;
            if (RenderSettings.skybox != null)
            {
                _sky = new Material(RenderSettings.skybox); RenderSettings.skybox = _sky;   // runtime copy, the asset is untouched
                if (_sky.HasProperty("_Exposure")) _skyExp = _sky.GetFloat("_Exposure");
            }
            _vines = FindObjectsByType<VineSway>();
            _eyes = FindObjectsByType<GlowingEyes>();
        }

        void Update()
        {
            float target = 0f;
            if (player) target = Mathf.InverseLerp(startZ, caveZ, player.position.z) * darkestAtCave;
            var obj = JungleObjectives.I;
            if (obj != null && obj.Step >= 4) target = 1f;           // fuse taken -> full night
            _night = Mathf.MoveTowards(_night, Mathf.Max(target, obj != null && obj.Step >= 4 ? 1f : 0f), Time.deltaTime * 0.08f);

            if (sun) { sun.intensity = Mathf.Lerp(_sunI, _sunI * nightLightScale, _night); sun.color = Color.Lerp(_sunC, nightLightColor, _night); }
            RenderSettings.fogDensity = Mathf.Lerp(_fogD, _fogD * nightFogScale, _night) * ExtraFog;
            RenderSettings.fogColor = Color.Lerp(_fogC, nightFogColor, _night);
            RenderSettings.ambientIntensity = Mathf.Lerp(_ambI, _ambI * 0.35f, _night);
            if (_sky != null && _skyExp >= 0f) _sky.SetFloat("_Exposure", Mathf.Lerp(_skyExp, _skyExp * 0.25f, _night));

            bool isNight = _night > 0.55f;
            if (_vines != null) foreach (var v in _vines) if (v) v.isNight = isNight;
            if (_eyes != null) foreach (var e in _eyes) if (e) e.nightBoost = _night;
        }
    }
}
