using UnityEngine;

namespace Gamora.Core
{
    /// <summary>
    /// Procedural audio synthesizer (ocean waves bed, crate creak, pickup chime, monkey screech, radio static).
    /// Ensures the scene is never silent even before bespoke audio assets are imported.
    /// </summary>
    public class BeachAudioSynth : MonoBehaviour
    {
        public static BeachAudioSynth Instance { get; private set; }

        public static float AmbientGain = 0.35f;
        public static float SfxGain = 0.75f;

        AudioSource _ambientSrc;
        AudioSource _sfxSrc;
        AudioSource _radioSrc;

        AudioClip _oceanClip;
        AudioClip _pickupClip;
        AudioClip _crateClip;
        AudioClip _monkeyClip;
        AudioClip _radioClip;

        const int SampleRate = 22050;

        void Awake()
        {
            Instance = this;

            _oceanClip  = AudioLibrary.Load("Ambient/amb_ocean_waves") ?? CreateOceanLoop(6f);
            _pickupClip = AudioLibrary.Load("Interactions/sfx_pickup_item") ?? CreatePickupChime();
            _crateClip  = AudioLibrary.Load("Interactions/sfx_crate_open_wood") ?? CreateCrateOpen();
            _monkeyClip = AudioLibrary.Load("Jungle/sfx_monkey_chatter") ?? CreateMonkeyScreech();
            _radioClip  = AudioLibrary.Load("Interactions/sfx_radio_static_loop") ?? CreateRadioStatic(3f);

            _ambientSrc = gameObject.AddComponent<AudioSource>();
            _ambientSrc.clip = _oceanClip;
            _ambientSrc.loop = true;
            _ambientSrc.spatialBlend = 0f;
            _ambientSrc.volume = AmbientGain;
            _ambientSrc.Play();

            _sfxSrc = gameObject.AddComponent<AudioSource>();
            _sfxSrc.spatialBlend = 0f;

            _radioSrc = gameObject.AddComponent<AudioSource>();
            _radioSrc.clip = _radioClip;
            _radioSrc.loop = true;
            _radioSrc.spatialBlend = 0f;
            _radioSrc.volume = SfxGain * 0.45f;
        }

        public void PlayPickup()
        {
            if (_sfxSrc == null) return;
            _sfxSrc.pitch = Random.Range(0.92f, 1.08f);
            _sfxSrc.PlayOneShot(_pickupClip, SfxGain * 0.85f);
        }

        public void PlayCrateOpen()
        {
            if (_sfxSrc == null) return;
            _sfxSrc.pitch = Random.Range(0.94f, 1.06f);
            _sfxSrc.PlayOneShot(_crateClip, SfxGain);
        }

        public void PlayMonkeyScreech()
        {
            if (_sfxSrc == null) return;
            _sfxSrc.pitch = 1f;
            _sfxSrc.PlayOneShot(_monkeyClip, SfxGain * 0.9f);
        }

        public void SetRadioPlaying(bool active)
        {
            if (_radioSrc == null) return;
            _radioSrc.volume = SfxGain * 0.40f;
            if (active && !_radioSrc.isPlaying)
            {
                AudioLibrary.Play2D("Interactions/sfx_radio_squelch_on", SfxGain * 0.7f);
                _radioSrc.Play();
            }
            else if (!active && _radioSrc.isPlaying)
            {
                _radioSrc.Stop();
            }
        }

        static AudioClip CreateOceanLoop(float seconds)
        {
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            var rng = new System.Random(17);
            float brown = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.96f + white * 0.08f, -1f, 1f);
                float t = (float)i / n;
                float swell = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f);
                data[i] = brown * swell * 0.65f;
            }
            ApplyFade(data, (int)(SampleRate * 0.08f));
            var clip = AudioClip.Create("Synth_OceanWaves", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreatePickupChime()
        {
            float dur = 0.14f;
            int n = (int)(SampleRate * dur);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float freq = Mathf.Lerp(880f, 1320f, u);
                phase += freq * Mathf.PI * 2f / SampleRate;
                float env = Mathf.Pow(1f - u, 1.5f);
                data[i] = Mathf.Sin(phase) * env * 0.5f;
            }
            ApplyFade(data, (int)(SampleRate * 0.005f));
            var clip = AudioClip.Create("Synth_Pickup", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateCrateOpen()
        {
            float dur = 0.32f;
            int n = (int)(SampleRate * dur);
            var data = new float[n];
            var rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.88f + white * 0.12f;
                float thud = Mathf.Sin(u * 2f * Mathf.PI * 65f) * Mathf.Exp(-u * 14f);
                float creak = Mathf.Sin(u * 2f * Mathf.PI * Mathf.Lerp(180f, 340f, u)) * Mathf.Sin(u * Mathf.PI) * 0.25f;
                data[i] = Mathf.Clamp(thud * 0.7f + creak + lp * (1f - u) * 0.45f, -1f, 1f);
            }
            ApplyFade(data, (int)(SampleRate * 0.005f));
            var clip = AudioClip.Create("Synth_CrateOpen", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateMonkeyScreech()
        {
            float dur = 0.55f;
            int n = (int)(SampleRate * dur);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float chirp = Mathf.Sin(u * Mathf.PI * 6f);
                float freq = 1150f + chirp * 520f - u * 280f;
                phase += freq * Mathf.PI * 2f / SampleRate;
                float env = Mathf.Sin(u * Mathf.PI) * (0.65f + 0.35f * Mathf.Abs(chirp));
                data[i] = Mathf.Sin(phase) * env * 0.42f;
            }
            ApplyFade(data, (int)(SampleRate * 0.008f));
            var clip = AudioClip.Create("Synth_Monkey", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateRadioStatic(float seconds)
        {
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            var rng = new System.Random(99);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float bp = (white - prev) * 0.35f;
                prev = white * 0.75f;
                // Faint intermittent SOS-style beacon tone
                bool beep = ((int)(t * 3.5f) % 4) == 0;
                float tone = beep ? Mathf.Sin(t * Mathf.PI * 2f * 780f) * 0.14f : 0f;
                data[i] = Mathf.Clamp(bp * 0.35f + tone, -1f, 1f);
            }
            ApplyFade(data, (int)(SampleRate * 0.02f));
            var clip = AudioClip.Create("Synth_RadioStatic", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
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
