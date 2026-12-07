using UnityEngine;

namespace Gamora.Core
{
    /// <summary>
    /// Procedural audio synthesizer for Army Camp: canyon dusk wind, storm rain, thunder, helicopter rotors, and SFX.
    /// </summary>
    public class CampAudioSynth : MonoBehaviour
    {
        public static CampAudioSynth Instance { get; private set; }
        public static float AmbientGain = 0.35f;
        public static float SfxGain = 0.75f;

        AudioSource _windSrc;
        AudioSource _rainSrc;
        AudioSource _heliSrc;
        AudioSource _sfxSrc;

        AudioClip _pickupClip;
        AudioClip[] _thunderClips;

        const int SampleRate = 22050;

        void Awake()
        {
            Instance = this;

            _pickupClip = AudioLibrary.Load("Interactions/sfx_pickup_item") ?? CreatePickupChime();
            _thunderClips = AudioLibrary.LoadVariants("Storm/sfx_thunder_crack_01", "Storm/sfx_thunder_crack_02");
            if (_thunderClips.Length == 0) _thunderClips = new[] { CreateThunder() };

            _windSrc = gameObject.AddComponent<AudioSource>();
            _windSrc.clip = AudioLibrary.Load("Ambient/amb_canyon_wind") ?? CreateWindLoop(5f);
            _windSrc.loop = true;
            _windSrc.volume = AmbientGain;
            _windSrc.Play();

            _rainSrc = gameObject.AddComponent<AudioSource>();
            _rainSrc.clip = AudioLibrary.Load("Ambient/amb_storm_rain_heavy") ?? CreateRainLoop(4f);
            _rainSrc.loop = true;
            _rainSrc.volume = 0f;

            _heliSrc = gameObject.AddComponent<AudioSource>();
            _heliSrc.clip = AudioLibrary.Load("Storm/sfx_helicopter_rotor_loop") ?? CreateRotorLoop(2f);
            _heliSrc.loop = true;
            _heliSrc.volume = 0f;

            _sfxSrc = gameObject.AddComponent<AudioSource>();
        }

        public void PlayPickup()
        {
            if (_sfxSrc == null) return;
            _sfxSrc.pitch = Random.Range(0.94f, 1.06f);
            _sfxSrc.PlayOneShot(_pickupClip, SfxGain * 0.85f);
        }

        public void SetStormActive(bool active, float heliVolume = 0f)
        {
            if (_rainSrc != null)
            {
                _rainSrc.volume = active ? AmbientGain * 1.25f : 0f;
                if (active && !_rainSrc.isPlaying) _rainSrc.Play();
                else if (!active && _rainSrc.isPlaying) _rainSrc.Stop();
            }
            if (_heliSrc != null)
            {
                _heliSrc.volume = active ? SfxGain * heliVolume : 0f;
                if (active && heliVolume > 0.01f && !_heliSrc.isPlaying) _heliSrc.Play();
                else if (!active && _heliSrc.isPlaying) _heliSrc.Stop();
            }
        }

        public void PlayThunder()
        {
            if (_sfxSrc == null) return;
            AudioLibrary.PlayRandom(_sfxSrc, _thunderClips, SfxGain * 0.9f, 0.9f, 1.08f);
        }

        static AudioClip CreateWindLoop(float sec)
        {
            int n = (int)(SampleRate * sec);
            var data = new float[n];
            var rng = new System.Random(21);
            float b = 0f;
            for (int i = 0; i < n; i++)
            {
                b = Mathf.Clamp(b * 0.975f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.055f, -1f, 1f);
                float gust = 0.6f + 0.4f * Mathf.Sin((float)i / n * Mathf.PI * 2f);
                data[i] = b * gust * 0.55f;
            }
            ApplyFade(data, (int)(SampleRate * 0.06f));
            var c = AudioClip.Create("Synth_CanyonWind", n, 1, SampleRate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip CreateRainLoop(float sec)
        {
            int n = (int)(SampleRate * sec);
            var data = new float[n];
            var rng = new System.Random(73);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.65f + w * 0.35f;
                data[i] = lp * 0.35f;
            }
            ApplyFade(data, (int)(SampleRate * 0.05f));
            var c = AudioClip.Create("Synth_StormRain", n, 1, SampleRate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip CreateRotorLoop(float sec)
        {
            int n = (int)(SampleRate * sec);
            var data = new float[n];
            var rng = new System.Random(55);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 13f), 3f);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.85f + w * 0.15f;
                float bass = Mathf.Sin(t * Mathf.PI * 2f * 42f) * 0.28f;
                data[i] = Mathf.Clamp((lp * 0.8f + bass) * (0.25f + 0.75f * pulse), -1f, 1f);
            }
            ApplyFade(data, (int)(SampleRate * 0.02f));
            var c = AudioClip.Create("Synth_HeliRotor", n, 1, SampleRate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip CreateThunder()
        {
            float sec = 1.6f;
            int n = (int)(SampleRate * sec);
            var data = new float[n];
            var rng = new System.Random(101);
            float b = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                b = Mathf.Clamp(b * 0.94f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.16f, -1f, 1f);
                float env = Mathf.Pow(1f - u, 1.4f);
                data[i] = b * env * 0.9f;
            }
            ApplyFade(data, (int)(SampleRate * 0.01f));
            var c = AudioClip.Create("Synth_Thunder", n, 1, SampleRate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip CreatePickupChime()
        {
            int n = (int)(SampleRate * 0.14f);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                phase += Mathf.Lerp(880f, 1320f, u) * Mathf.PI * 2f / SampleRate;
                data[i] = Mathf.Sin(phase) * Mathf.Pow(1f - u, 1.5f) * 0.5f;
            }
            ApplyFade(data, (int)(SampleRate * 0.005f));
            var c = AudioClip.Create("Synth_CampPickup", n, 1, SampleRate, false);
            c.SetData(data, 0);
            return c;
        }

        static void ApplyFade(float[] data, int fadeSamples)
        {
            int count = Mathf.Min(fadeSamples, data.Length / 2);
            for (int i = 0; i < count; i++)
            {
                float g = (float)i / count;
                data[i] *= g;
                data[data.Length - 1 - i] *= g;
            }
        }
    }
}
