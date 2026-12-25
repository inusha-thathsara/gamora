using System.Collections;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Rain that starts midway through the jungle as it gets dark, gets heavier near the cave
    /// and turns into a storm with lightning after the fuse is taken.
    /// Stops under the cave ceiling. Also makes the wind stronger, the fog thicker and the water ripple.
    /// </summary>
    public class JungleRain : MonoBehaviour
    {
        public JungleDusk dusk;
        [Range(0f, 1f)] public float startAtNight = 0.02f;
        [Range(0f, 1f)] public float fullAtNight = 0.5f;
        public Material dropMaterial;
        public int maxDropsPerSecond = 1800;
        public float area = 34f;
        public float Intensity { get; private set; }
        [Tooltip(">= 0 forces this rain strength (used by cutscenes). -1 = follow the dusk.")]
        public float forceIntensity = -1f;
        /// <summary>A cutscene camera the rain should surround instead of the player's (null = the player's).</summary>
        [System.NonSerialized] public Transform follow;
        [Tooltip("Show the 'it's starting to rain' message.")] public bool announce = true;

        ParticleSystem _ps; Transform _drops; AudioSource _audio; Light _flash; Transform _cam;
        float _nextFlash; bool _announced;

        void Start()
        {
            if (dusk == null) dusk = FindAnyObjectByType<JungleDusk>();

            var g = new GameObject("RainDrops");
            g.transform.SetParent(transform, false);
            g.transform.rotation = Quaternion.Euler(90f, 0f, 0f);      // emit straight down
            _drops = g.transform;
            _ps = g.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = 1.5f; main.startSpeed = 21f; main.startSize = 0.022f;
            main.startColor = new Color(0.72f, 0.78f, 0.9f, 0.38f);
            main.maxParticles = Mathf.CeilToInt(maxDropsPerSecond * 1.6f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = _ps.emission; em.rateOverTime = 0f;
            var sh = _ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(area, area, 1f);
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2f; r.velocityScale = 0.045f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            if (dropMaterial != null) r.sharedMaterial = dropMaterial;
            _ps.Play();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.clip = RainClip(); _audio.loop = true; _audio.spatialBlend = 0f; _audio.volume = 0f; _audio.Play();

            var lg = new GameObject("LightningFlash"); lg.transform.SetParent(transform, false);
            lg.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            _flash = lg.AddComponent<Light>(); _flash.type = LightType.Directional; _flash.color = new Color(0.75f, 0.82f, 1f);
            _flash.intensity = 0f; _flash.shadows = LightShadows.None; _flash.enabled = false;
            _nextFlash = Time.time + 20f;
        }

        void LateUpdate()
        {
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            float night = dusk != null ? dusk.Night : 0f;
            float target = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startAtNight, fullAtNight, night));
            Intensity = forceIntensity >= 0f ? forceIntensity : Mathf.MoveTowards(Intensity, Mathf.Max(target, 0.12f), Time.deltaTime * 0.05f);   // always at least a light drizzle
            float cave = JungleAmbience.I != null ? JungleAmbience.I.CaveBlend : 0f;

            var cam = follow != null ? follow : _cam;
            if (cam != null)
            {
                var fwd = cam.forward; fwd.y = 0f;
                _drops.position = cam.position + Vector3.up * 16f + fwd.normalized * 6f;
            }
            var em = _ps.emission; em.rateOverTime = maxDropsPerSecond * Intensity * (1f - cave);
            _audio.volume = Intensity * 0.55f * (1f - cave * 0.75f);

            JungleWind.StormBoost = 1f + Intensity * 0.9f;
            JungleDusk.ExtraFog = 1f + Intensity * 0.5f;
            LiveWater.Rain = Intensity;

            if (!_announced && announce && Intensity > 0.05f)
            {
                _announced = true;
                JungleAmbience.I?.PlayThunder(0.2f);
                MadushaScreenFX.I.Message("Thunder rumbles... it's starting to rain.", 2.5f);
            }
            if (Intensity > 0.5f && cave < 0.5f && Time.time > _nextFlash)
            {
                _nextFlash = Time.time + Random.Range(12f, 28f) / Intensity;
                StartCoroutine(Lightning());
            }
        }

        IEnumerator Lightning()
        {
            _flash.enabled = true;
            _flash.transform.rotation = Quaternion.Euler(Random.Range(35f, 70f), Random.Range(0f, 360f), 0f);
            float[] seq = { 2.2f, 0.2f, 1.6f, 0.4f, 0f };
            foreach (var v in seq) { _flash.intensity = v * Intensity; yield return new WaitForSeconds(Random.Range(0.04f, 0.09f)); }
            _flash.enabled = false;
            MadushaScreenFX.I.WhiteFlash(0.12f * Intensity);
            JungleAmbience.I?.PlayThunder(Random.Range(0.4f, 1.8f));
        }

        void OnDisable()
        {
            JungleWind.StormBoost = 1f; JungleDusk.ExtraFog = 1f; LiveWater.Rain = 0f;
        }

        static AudioClip RainClip()
        {
            const int SR = 22050; float len = 6f; int n = (int)(len * SR);
            var d = new float[n]; var rng = new System.Random(3); float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (w - lp); lp2 += 0.05f * (w - lp2);
                float s = lp * 0.35f + lp2 * 0.9f;
                if (rng.NextDouble() < 0.0015) s += ((float)rng.NextDouble() - 0.5f) * 0.6f;   // close drops
                d[i] = s;
            }
            int fade = SR / 2;   // crossfade the ends so the loop is seamless
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[n - fade + i] * (1f - k); }
            var clip = AudioClip.Create("Rain", n - fade, 1, SR, false);
            var outD = new float[n - fade]; System.Array.Copy(d, outD, n - fade); clip.SetData(outD, 0);
            return clip;
        }
    }
}
