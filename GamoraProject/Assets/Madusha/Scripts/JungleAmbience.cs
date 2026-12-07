using System.Collections;
using UnityEngine;
using Gamora.Core;

namespace Gamora.Madusha
{
    /// <summary>
    /// Procedural creepy soundscape (no audio files needed):
    /// jungle = gusting wind + crickets + random distant calls, twig snaps, whispers around the player;
    /// cave   = low rumble + water drips + echoing creaks. Switches automatically when the player is under the cave ceiling.
    /// Also offers PlayRadioStatic() and PlayChime() for the objective / puzzle scripts.
    /// </summary>
    public class JungleAmbience : MonoBehaviour
    {
        public static JungleAmbience I { get; private set; }
        [Range(0f, 1f)] public float volume = 0.52f;
        public Transform player;
        public string caveColliderName = "CaveTunnel";

        const int SR = 22050;
        AudioSource _wind, _insects, _cave, _sfx2D;
        AudioClip _windClip, _insectClip, _caveClip, _owl, _growl, _snap, _whisper, _screech, _drip, _creak, _static, _chime, _rumble;
        AudioClip _stoneClick, _paper, _footstep;
        bool _inCave; float _caveBlend;

        void Awake()
        {
            I = this;
            var rng = new System.Random(7);
            _windClip = AudioLibrary.Load("Ambient/amb_jungle_wind_birds") ?? Wind(8f, rng);
            _insectClip = AudioLibrary.Load("Ambient/amb_jungle_insects_night") ?? Insects(6f, rng);
            _caveClip = AudioLibrary.Load("Ambient/amb_cave_drone_drips") ?? CaveDrone(8f, rng);
            _owl = AudioLibrary.Load("Jungle/sfx_owl_hoot") ?? Owl();
            _growl = AudioLibrary.Load("Jungle/sfx_creature_growl") ?? Growl(rng);
            _snap = AudioLibrary.Load("Jungle/sfx_twig_snap") ?? Snap(rng);
            _whisper = AudioLibrary.Load("Jungle/sfx_whisper_eerie") ?? Whisper(rng);
            _screech = AudioLibrary.Load("Jungle/sfx_monkey_chatter") ?? Screech();
            _drip = AudioLibrary.Load("Jungle/sfx_water_drip") ?? Drip();
            _creak = AudioLibrary.Load("Jungle/sfx_cave_creak") ?? Creak(rng);
            _static = AudioLibrary.Load("Interactions/sfx_radio_static_loop") ?? StaticNoise(rng);
            _chime = AudioLibrary.Load("Jungle/sfx_crystal_chime") ?? Chime();
            _rumble = AudioLibrary.Load("Jungle/sfx_stone_door_rumble") ?? Rumble(rng);
            _stoneClick = AudioLibrary.Load("Jungle/sfx_stone_dial_click") ?? _snap;
            _paper = AudioLibrary.Load("Interactions/sfx_paper_rustle") ?? _snap;
            _footstep = AudioLibrary.Load("Footsteps/step_dirt_leaves_01") ?? _snap;
            _wind = Loop(_windClip); _insects = Loop(_insectClip); _cave = Loop(_caveClip); _cave.volume = 0;
            _sfx2D = gameObject.AddComponent<AudioSource>(); _sfx2D.spatialBlend = 0;
        }
        AudioSource Loop(AudioClip c) { var s = gameObject.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.spatialBlend = 0; s.Play(); return s; }

        void Start()
        {
            if (player == null) { var p = FindAnyObjectByType<Gamora.Player.PlayerStats>(); if (p) player = p.transform; }
            StartCoroutine(RandomSounds());
        }

        void Update()
        {
            if (player != null)
            {
                _inCave = Physics.Raycast(player.position + Vector3.up * 0.5f, Vector3.up, out var h, 12f) && h.collider.name == caveColliderName;
            }
            _caveBlend = Mathf.MoveTowards(_caveBlend, _inCave ? 1f : 0f, Time.deltaTime * 0.7f);
            float gust = 0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 0.12f, 1.7f);
            _wind.volume = volume * 0.55f * gust * (1f - _caveBlend);
            _insects.volume = volume * 0.25f * (1f - _caveBlend);
            _cave.volume = volume * 0.5f * _caveBlend;
        }

        IEnumerator RandomSounds()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(_inCave ? 2.5f : 5f, _inCave ? 6f : 13f));
                if (player == null) continue;
                AudioClip c;
                if (_inCave) c = Random.value < 0.7f ? _drip : _creak;
                else { float r = Random.value; c = r < 0.25f ? _owl : r < 0.45f ? _snap : r < 0.65f ? _whisper : r < 0.82f ? _growl : _screech; }
                float dist = c == _snap || c == _whisper || c == _drip ? Random.Range(4f, 10f) : Random.Range(15f, 35f);
                var dir = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward;
                Play3D(c, player.position + dir * dist + Vector3.up * Random.Range(0.5f, 4f), c == _drip ? 0.6f : 0.9f);
            }
        }

        void Play3D(AudioClip c, Vector3 pos, float vol)
        {
            var g = new GameObject("AmbientSound"); g.transform.position = pos;
            var s = g.AddComponent<AudioSource>(); s.clip = c; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f; s.maxDistance = 60f; s.volume = vol * volume; s.pitch = Random.Range(0.85f, 1.1f);
            s.Play(); Destroy(g, c.length / s.pitch + 0.2f);
        }

        public void PlayRadioStatic() { if (_sfx2D) _sfx2D.PlayOneShot(_static, volume * 0.8f); }
        public void PlayChime() { if (_sfx2D) _sfx2D.PlayOneShot(_chime, volume); }
        public void PlayRumble() { if (_sfx2D) _sfx2D.PlayOneShot(_rumble, volume); }
        public void PlayGrowlAt(Vector3 pos) { Play3D(_growl, pos, 1f); }
        public void PlayStoneClick() { if (_sfx2D) { _sfx2D.pitch = Random.Range(0.9f, 1.08f); _sfx2D.PlayOneShot(_stoneClick, volume * 0.8f); _sfx2D.pitch = 1f; } }
        public void PlayFootstepAt(Vector3 pos) { Play3D(_footstep, pos, 0.85f); }
        public void PlayWhisperAt(Vector3 pos) { Play3D(_whisper, pos, 1f); }
        public void PlayPaper() { if (_sfx2D) _sfx2D.PlayOneShot(_paper, volume * 0.7f); }

        // ---------------- synth ----------------
        static AudioClip Make(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, SR, false); c.SetData(d, 0); return c; }
        static float Env(float t, float a, float r, float len) => Mathf.Clamp01(t / a) * Mathf.Clamp01((len - t) / r);
        static AudioClip Wind(float len, System.Random r)
        {
            int n = (int)(len * SR); var d = new float[n]; float b = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR; float w = (float)r.NextDouble() * 2 - 1;
                b = (b + 0.02f * w) / 1.02f;                                   // brown noise
                float m = 0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * t / len * 2) * Mathf.Sin(2 * Mathf.PI * t / len * 3 + 1);
                float cut = 0.02f + 0.06f * m; lp += cut * (b * 6 - lp);
                d[i] = lp * (0.4f + 0.6f * m) * 0.9f;
            }
            Fade(d, 0.3f); return Make("Wind", d);
        }
        static AudioClip Insects(float len, System.Random r)
        {
            int n = (int)(len * SR); var d = new float[n];
            for (int k = 0; k < 3; k++)
            {
                float f = 3800 + k * 700, rate = 14 + k * 5, ph = (float)r.NextDouble() * 6;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    float pulse = Mathf.Max(0, Mathf.Sin(2 * Mathf.PI * rate * t + ph)); pulse = Mathf.Pow(pulse, 8);
                    float burst = Mathf.Sin(2 * Mathf.PI * t * 0.25f * (k + 1) + ph) > -0.2f ? 1 : 0;
                    d[i] += Mathf.Sin(2 * Mathf.PI * f * t) * pulse * burst * 0.12f;
                }
            }
            Fade(d, 0.2f); return Make("Insects", d);
        }
        static AudioClip CaveDrone(float len, System.Random r)
        {
            int n = (int)(len * SR); var d = new float[n]; float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float drone = Mathf.Sin(2 * Mathf.PI * 55 * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 55.6f * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 82.5f * t) * 0.12f;
                lp += 0.01f * (((float)r.NextDouble() * 2 - 1) - lp);
                d[i] = (drone * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * t / len)) + lp * 2f) * 0.5f;
            }
            Fade(d, 0.3f); return Make("CaveDrone", d);
        }
        static AudioClip Owl()
        {
            float len = 1.6f; int n = (int)(len * SR); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR; float hoot1 = t < 0.45f ? Env(t, 0.05f, 0.2f, 0.45f) : 0;
                float t2 = t - 0.6f; float hoot2 = t2 > 0 && t2 < 0.8f ? Env(t2, 0.08f, 0.4f, 0.8f) : 0;
                float f = t < 0.5f ? 360 : 330 - t2 * 30;
                d[i] = Mathf.Sin(2 * Mathf.PI * f * t) * (hoot1 + hoot2) * 0.6f;
            }
            return Make("Owl", d);
        }
        static AudioClip Growl(System.Random r)
        {
            float len = 1.8f; int n = (int)(len * SR); var d = new float[n]; float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR; float f = 70 + 25 * Mathf.Sin(t * 9);
                lp += 0.08f * (((float)r.NextDouble() * 2 - 1) - lp);
                d[i] = (Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + lp * 1.5f) * Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 11 * t)) * Env(t, 0.3f, 0.6f, len) * 0.8f;
            }
            return Make("Growl", d);
        }
        static AudioClip Snap(System.Random r)
        {
            float len = 0.25f; int n = (int)(len * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = ((float)r.NextDouble() * 2 - 1) * Mathf.Exp(-t * 60) * 0.9f + ((float)r.NextDouble() * 2 - 1) * (t > 0.06f ? Mathf.Exp(-(t - 0.06f) * 80) * 0.5f : 0); }
            return Make("Snap", d);
        }
        static AudioClip Whisper(System.Random r)
        {
            float len = 1.4f; int n = (int)(len * SR); var d = new float[n]; float bp1 = 0, bp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR; float w = (float)r.NextDouble() * 2 - 1;
                bp1 += 0.35f * (w - bp1); bp2 += 0.3f * (bp1 - bp2);          // airy band
                float syll = Mathf.Max(0, Mathf.Sin(2 * Mathf.PI * 3.2f * t)); 
                d[i] = (bp1 - bp2) * syll * Env(t, 0.2f, 0.4f, len) * 1.6f;
            }
            return Make("Whisper", d);
        }
        static AudioClip Screech()
        {
            float len = 0.9f; int n = (int)(len * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; float f = 1400 + 900 * Mathf.Sin(t * 14) - t * 600; d[i] = Mathf.Sin(2 * Mathf.PI * f * t) * Env(t, 0.03f, 0.4f, len) * 0.35f; }
            return Make("Screech", d);
        }
        static AudioClip Drip()
        {
            float len = 0.6f; int n = (int)(len * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; float f = 1200 + 900 * Mathf.Exp(-t * 30); d[i] = Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 18) * 0.6f; }
            return Make("Drip", d);
        }
        static AudioClip Creak(System.Random r)
        {
            float len = 1.2f; int n = (int)(len * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; float f = 180 + 60 * Mathf.Sin(t * 5); float buzz = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)); d[i] = buzz * Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 30 * t)) * Env(t, 0.2f, 0.5f, len) * 0.15f; }
            return Make("Creak", d);
        }
        static AudioClip StaticNoise(System.Random r)
        {
            float len = 1.2f; int n = (int)(len * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = ((float)r.NextDouble() * 2 - 1) * (0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * 7 * t)) * Env(t, 0.02f, 0.3f, len) * 0.35f; }
            return Make("Static", d);
        }
        static AudioClip Chime()
        {
            float len = 1.5f; int n = (int)(len * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = (Mathf.Sin(2 * Mathf.PI * 880 * t) + 0.6f * Mathf.Sin(2 * Mathf.PI * 1320 * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 1760 * t)) * Mathf.Exp(-t * 3) * 0.25f; }
            return Make("Chime", d);
        }
        static AudioClip Rumble(System.Random r)
        {
            float len = 3f; int n = (int)(len * SR); var d = new float[n]; float lp = 0;
            for (int i = 0; i < n; i++) { float t = i / (float)SR; lp += 0.02f * (((float)r.NextDouble() * 2 - 1) - lp); d[i] = (lp * 6 + Mathf.Sin(2 * Mathf.PI * 40 * t) * 0.3f) * Env(t, 0.3f, 1f, len) * 0.9f; }
            return Make("Rumble", d);
        }
        static void Fade(float[] d, float sec)
        {
            int f = (int)(sec * SR);
            for (int i = 0; i < f && i < d.Length; i++) { float k = i / (float)f; d[i] *= k; d[d.Length - 1 - i] *= k; }
            // crossfade start/end so the loop is seamless
        }
    }
}
