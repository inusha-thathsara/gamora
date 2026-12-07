using UnityEngine;

namespace Gamora.Core
{
    /// <summary>
    /// Procedural Web/Runtime-safe audio synthesizer for the Tower Site:
    /// mountain wind loop, diesel generator hum, short-circuit sparks, repair chimes, and activation klaxon.
    /// </summary>
    public class TowerAudioSynth : MonoBehaviour
    {
        public static TowerAudioSynth Instance { get; private set; }

        AudioSource _windSource;
        AudioSource _genSource;
        AudioSource _sfxSource;
        AudioClip _sparkClip;
        AudioClip _stepClip;
        AudioClip _lockClip;
        AudioClip _activateClip;
        AudioClip _errorClip;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            _windSource = gameObject.AddComponent<AudioSource>();
            _windSource.loop = true;
            _windSource.volume = 0.28f;
            _windSource.clip = AudioLibrary.Load("Ambient/amb_mountain_wind") ?? CreateWindClip();
            _windSource.Play();

            _genSource = gameObject.AddComponent<AudioSource>();
            _genSource.loop = true;
            _genSource.volume = 0f;
            _genSource.clip = AudioLibrary.Load("Tower/sfx_generator_start_loop") ?? CreateGeneratorClip();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.volume = 0.75f;

            _sparkClip = AudioLibrary.Load("Tower/sfx_electric_spark") ?? CreateSparkClip();
            _stepClip = AudioLibrary.Load("Tower/sfx_cable_plug_clunk") ?? CreateChimeClip(480f, 720f, 0.24f);
            _lockClip = AudioLibrary.Load("Tower/sfx_radio_tuner_lock") ?? CreateChimeClip(660f, 990f, 0.30f);
            _activateClip = AudioLibrary.Load("Tower/sfx_tower_beacon_siren") ?? CreateActivateClip();
            _errorClip = AudioLibrary.Load("Tower/sfx_error_buzzer") ?? CreateChimeClip(240f, 170f, 0.22f);
        }

        public void SetGeneratorRunning(bool running)
        {
            if (running)
            {
                if (!_genSource.isPlaying) _genSource.Play();
                _genSource.volume = 0.26f;
            }
            else
            {
                _genSource.volume = 0f;
                _genSource.Stop();
            }
        }

        public void PlayStepSuccess() => _sfxSource.PlayOneShot(_stepClip, 0.7f);
        public void PlayFrequencyLock() => _sfxSource.PlayOneShot(_lockClip, 0.8f);
        public void PlayTowerActivate() => _sfxSource.PlayOneShot(_activateClip, 0.85f);
        public void PlaySpark() => _sfxSource.PlayOneShot(_sparkClip, 0.45f);
        public void PlayError() => _sfxSource.PlayOneShot(_errorClip, 0.55f);

        static AudioClip CreateWindClip()
        {
            int sr = 22050, len = sr * 4;
            float[] data = new float[len];
            var rng = new System.Random(901);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float gust = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 0.5f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.94f + n * 0.06f;
                data[i] = lp * gust * 1.4f;
            }
            var clip = AudioClip.Create("TowerWind", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateGeneratorClip()
        {
            int sr = 22050, len = sr * 2;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float hum = Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.45f
                          + Mathf.Sin(2f * Mathf.PI * 116f * t) * 0.25f
                          + Mathf.Sin(2f * Mathf.PI * 29f * t) * 0.30f;
                data[i] = hum * 0.5f;
            }
            var clip = AudioClip.Create("GeneratorHum", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateSparkClip()
        {
            int sr = 22050, len = (int)(sr * 0.22f);
            float[] data = new float[len];
            var rng = new System.Random(902);
            for (int i = 0; i < len; i++)
            {
                float env = 1f - i / (float)len;
                data[i] = (float)(rng.NextDouble() * 2.0 - 1.0) * env * env * 0.7f;
            }
            var clip = AudioClip.Create("SparkCrackle", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateChimeClip(float f0, float f1, float dur)
        {
            int sr = 22050, len = (int)(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float freq = Mathf.Lerp(f0, f1, u);
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sr)) * env * 0.55f;
            }
            var clip = AudioClip.Create("TowerChime", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateActivateClip()
        {
            int sr = 22050, len = (int)(sr * 1.4f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 880f, u) * t) * 0.5f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 6f * t);
                data[i] = sweep * pulse * (1f - u * 0.3f);
            }
            var clip = AudioClip.Create("TowerActivate", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
