using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Gamora.Madusha
{
    /// <summary>
    /// Film-like colour grade for every scene, built at runtime from the scene's look profile
    /// (the team's own Global Volumes stay untouched; this one simply has a higher priority).
    /// Also gives the arrival intro a soft depth-of-field "focus pull".
    /// </summary>
    public class CinematicLook : MonoBehaviour
    {
        public static CinematicLook I { get; private set; }
        DepthOfField _dof; Volume _vol; ColorAdjustments _ca; Vignette _vig; FilmGrain _grain; float _baseSat, _baseExp, _baseVig, _baseGrain, _baseCon; Color _baseFilter = Color.white;

        public static void Apply(SceneLookProfile p)
        {
            if (p == null || !p.cinematic) return;
            var go = new GameObject("MadushaCinematicLook");
            var c = go.AddComponent<CinematicLook>(); I = c;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = profile.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(p.exposure); ca.contrast.Override(p.contrast); ca.saturation.Override(p.saturation); ca.colorFilter.Override(p.colorFilter);
            c._ca = ca; c._baseCon = p.contrast; c._baseSat = p.saturation; c._baseExp = p.exposure; c._baseFilter = p.colorFilter;
            var st = profile.Add<SplitToning>(true); st.shadows.Override(p.shadowTint); st.highlights.Override(p.highlightTint); st.balance.Override(-10f);
            var b = profile.Add<Bloom>(true); b.intensity.Override(p.bloom); b.threshold.Override(1.1f); b.scatter.Override(0.6f); b.clamp.Override(4f);   // clamp: a sun glint on the sea can never flood the screen white
            var v = profile.Add<Vignette>(true); v.intensity.Override(p.vignette); v.smoothness.Override(0.45f); v.color.Override(Color.black); c._vig = v; c._baseVig = p.vignette;
            var fg = profile.Add<FilmGrain>(true); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(p.grain); c._grain = fg; c._baseGrain = p.grain;
            c._dof = profile.Add<DepthOfField>(true); c._dof.mode.Override(DepthOfFieldMode.Off);
            c._vol = go.AddComponent<Volume>(); c._vol.isGlobal = true; c._vol.priority = 50f; c._vol.sharedProfile = profile;

            foreach (var cam in Camera.allCameras)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) { data.renderPostProcessing = true; data.stopNaN = true; }   // some foliage shaders output NaN pixels; without this the glow spreads them into black blotches
            }
        }

        /// <summary>0 = sharp, 1 = background strongly blurred (only the near metres sharp).</summary>
        public void SetFocusBlur(float k)
        {
            if (_dof == null) return;
            if (k <= 0.01f) { _dof.mode.Override(DepthOfFieldMode.Off); return; }
            _dof.mode.Override(DepthOfFieldMode.Gaussian);
            _dof.gaussianStart.Override(Mathf.Lerp(40f, 2f, k));
            _dof.gaussianEnd.Override(Mathf.Lerp(80f, 14f, k));
            _dof.gaussianMaxRadius.Override(Mathf.Lerp(0.5f, 1.4f, k));
        }

        /// <summary>Memory look: colours drain to an old sepia photo (0 = normal, 1 = full memory). No brightness change.</summary>
        public void SetMemory(float k)
        {
            if (_ca == null) return;
            _ca.saturation.Override(Mathf.Lerp(_baseSat, -70f, k));
            _ca.colorFilter.Override(Color.Lerp(_baseFilter, new Color(1f, 0.88f, 0.72f), k));
            _ca.postExposure.Override(_baseExp);
        }

        /// <summary>Waking-up look: faded, grainy, old film washed in dark red, with a heavy red-black vignette (0 = normal, 1 = full).</summary>
        public void SetVintage(float k)
        {
            if (_ca == null) return;
            _ca.saturation.Override(Mathf.Lerp(_baseSat, -55f, k));
            _ca.colorFilter.Override(Color.Lerp(_baseFilter, new Color(1f, 0.5f, 0.45f), k));
            _ca.postExposure.Override(Mathf.Lerp(_baseExp, _baseExp - 0.35f, k));
            _ca.contrast.Override(Mathf.Lerp(_baseCon, -12f, k));
            if (_vig != null) { _vig.intensity.Override(Mathf.Lerp(_baseVig, 0.55f, k)); _vig.color.Override(Color.Lerp(Color.black, new Color(0.25f, 0f, 0f), k)); }
            if (_grain != null) { _grain.type.Override(k > 0.3f ? FilmGrainLookup.Medium4 : FilmGrainLookup.Thin1); _grain.intensity.Override(Mathf.Lerp(_baseGrain, 0.85f, k)); }
        }

        /// <summary>Stormy night look for cutscenes (0 = normal, 1 = dark storm).</summary>
        public void SetStorm(float k)
        {
            if (_ca == null) return;
            _ca.postExposure.Override(Mathf.Lerp(_baseExp, _baseExp - 1.8f, k));
            _ca.saturation.Override(Mathf.Lerp(_baseSat, -35f, k));
            _ca.colorFilter.Override(Color.Lerp(_baseFilter, new Color(0.6f, 0.7f, 0.85f), k));
        }

        /// <summary>Clear air (the summit): little grain, no blue cast.</summary>
        public void Clear()
        {
            if (_grain != null) { _baseGrain = 0.04f; _grain.intensity.Override(_baseGrain); }
            if (_ca != null)
            {
                _baseFilter = Color.Lerp(_baseFilter, Color.white, 0.75f); _ca.colorFilter.Override(_baseFilter);
                _baseSat = Mathf.Max(_baseSat, 0f); _ca.saturation.Override(_baseSat);
            }
        }

        void OnDestroy() { if (I == this) I = null; }
    }
}
