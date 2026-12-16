using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Makes surviving feel physical (uses the team's PlayerStats through its public API only):
    /// - heavy breathing when stamina is low, gasps when it runs out, blurred dark edges while exhausted;
    /// - a heartbeat + red pulse when health is low;
    /// - COLD: standing in the rain with nothing over your head (and no fire / lamp near) slowly chills you -
    ///   blue frosted edges, and then it starts to cost health. A roof, a tent, a campfire,
    ///   the running generator or a flare warms you back up;
    /// - falling from high up hurts;
    /// - the torch buzzes and flickers when its battery is nearly empty, and clicks off when it dies.
    /// </summary>
    public class SurvivalFX : MonoBehaviour
    {
        public static float Cold { get; private set; }               // 0..1
        public static float Warmth;                                  // set by flares / campfire etc. for a moment (0..1)

        PlayerStats _stats; FirstPersonController _fpc; CharacterController _cc;
        AudioSource _breath, _buzz; bool _breathRec, _breathOn; RawImage _edge, _frost; float _heartAt, _minVy, _nextColdMsg, _nextLightScan; bool _wasDead, _gasped, _torchDead;
        Light[] _lights = new Light[0];
        float _nextMedsTalk, _nextFoodTalk;

        void Start()
        {
            _stats = FindAnyObjectByType<PlayerStats>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _cc = _fpc != null ? _fpc.GetComponent<CharacterController>() : null;
            var rec = StoryFX.Sfx("breath_exhausted");
            _breath = StoryFX.Loop(gameObject, rec != null ? rec : StoryFX.Breath(), 0f); _breath.priority = 0;
            _breath.bypassEffects = true; _breath.bypassListenerEffects = true; _breath.bypassReverbZones = true;
            if (rec != null) rec.LoadAudioData();
            _breath.Pause(); _breathRec = rec != null;
            _buzz = StoryFX.Loop(gameObject, StoryFX.Buzz(), 0f);
            var canvas = MadushaUI.MakeCanvas(transform, "SurvivalFX", 490).transform;
            _edge = Full(canvas, EdgeTexture(), new Color(0f, 0f, 0f, 0f));
            _frost = Full(canvas, CornerTexture(), new Color(0.6f, 0.8f, 1f, 0f));
            Cold = 0f;
        }

        static RawImage Full(Transform parent, Texture tex, Color c)
        {
            var g = new GameObject("Edge", typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(parent, false);
            MadushaUI.Rect(g, Vector2.zero, Vector2.one);
            var im = g.GetComponent<RawImage>(); im.texture = tex; im.color = c; im.raycastTarget = false; return im;
        }

        void Update()
        {
            if (_stats == null) return;
            bool playing = _fpc != null && _fpc.enabled && !_stats.IsDead && Time.timeScale > 0f;
            float dt = Time.deltaTime;

            // ---- stamina: breathing ----
            float stam = _stats.MaxStamina > 0f ? _stats.Stamina / _stats.MaxStamina : 1f;
            float tired = Mathf.Clamp01((0.3f - stam) / 0.3f);   // drives the dark screen edges
            // breathing: starts once the bar is under 40%, keeps going while you recover until it's back over 60%
            if (!_breathOn && playing && stam < 0.4f) StartBreath();
            bool keep = playing && stam < 0.6f;
            float lvl = Mathf.Clamp01((0.6f - stam) / 0.6f);      // 0 at 60%, 1 when empty
            float target = keep ? (_breathRec ? Mathf.Lerp(0.45f, 1f, lvl) : Mathf.Lerp(0.35f, 0.7f, lvl)) : 0f;
            _breath.volume = Mathf.MoveTowards(_breath.volume, target, dt * (target > _breath.volume ? 3f : 0.4f));
            _breath.pitch = _breathRec ? 1f : 1f + lvl * 0.35f;
            if (_breathOn && !keep && _breath.volume <= 0.01f) { _breathOn = false; _breath.Pause(); }
            if (stam < 0.03f && playing && !_gasped) { _gasped = true; MadushaScreenFX.I.Message("...can't... breathe...", 1.2f); }
            if (stam > 0.25f) _gasped = false;

            // ---- health: heartbeat ----
            float hp = _stats.MaxHealth > 0f ? _stats.Health / _stats.MaxHealth : 1f;
            float hurt = Mathf.Clamp01((0.35f - hp) / 0.35f);
            if (playing && hurt > 0f && Time.time > _heartAt)
            {
                _heartAt = Time.time + Mathf.Lerp(1.4f, 0.75f, hurt);
                AudioLibrary.Play2D("UI/sfx_heartbeat_short", 0.35f + hurt * 0.5f, 0.9f, 0.95f);
            }
            // ---- he talks about it: low health -> medicine, hungry -> food (voiced, with long cooldowns) ----
            if (playing && Time.time > 20f)
            {
                float food = _stats.MaxHunger > 0f ? _stats.Hunger / _stats.MaxHunger : 1f;
                if (hp < 0.3f && Time.time > _nextMedsTalk) { _nextMedsTalk = Time.time + 75f; _nextFoodTalk = Mathf.Max(_nextFoodTalk, Time.time + 12f); StoryFX.Say("need_meds"); }
                else if (food < 0.25f && Time.time > _nextFoodTalk) { _nextFoodTalk = Time.time + 90f; _nextMedsTalk = Mathf.Max(_nextMedsTalk, Time.time + 12f); StoryFX.Say("need_food"); }
                if (hp > 0.5f) _nextMedsTalk = Mathf.Min(_nextMedsTalk, Time.time + 8f);       // healed up: can warn again next time
                if (food > 0.5f) _nextFoodTalk = Mathf.Min(_nextFoodTalk, Time.time + 8f);
            }
            float pulse = hurt > 0f ? 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(4.5f, 8f, hurt)) : 0f;
            var red = new Color(0.35f, 0f, 0f, hurt * (0.35f + 0.25f * pulse));
            var dark = new Color(0f, 0f, 0f, tired * 0.55f);
            _edge.color = !playing ? Color.clear : (hurt > tired * 0.8f ? red : dark);      // cutscenes stay clean

            // ---- cold in the rain ----
            if (playing)
            {
                if (Time.time > _nextLightScan) { _nextLightScan = Time.time + 2f; _lights = FindObjectsByType<Light>(); }
                var head = Camera.main != null ? Camera.main.transform.position : _fpc.transform.position + Vector3.up * 1.6f;
                bool raining = LiveWater.Rain > 0.25f && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "TowerSite";   // the summit is sheltered enough: no freezing there
                bool sheltered = !StoryFX.Exposed(head);
                bool warm = Warmth > 0.01f || NearWarmLight(head);
                if (raining && !sheltered && !warm) Cold = Mathf.Min(1f, Cold + dt / 150f);
                else Cold = Mathf.Max(0f, Cold - dt / (warm ? 8f : 20f));
                if (Cold > 0.6f) _stats.TakeDamage((Cold - 0.6f) * 1.5f * dt);
                if (Cold > 0.5f && Time.time > _nextColdMsg)
                {
                    _nextColdMsg = Time.time + 35f;
                    MadushaScreenFX.I.Message("You're freezing - get under cover, or near a fire or a lamp.", 3f);
                }
            }
            Warmth = Mathf.Max(0f, Warmth - dt);
            _frost.color = new Color(0.7f, 0.85f, 1f, playing ? Mathf.Clamp01((Cold - 0.35f) / 0.65f) * 0.22f : 0f);   // frost creeps in at the corners only

            // ---- falling hurts ----
            if (_cc != null && playing)
            {
                if (!_cc.isGrounded) _minVy = Mathf.Min(_minVy, _cc.velocity.y);
                else
                {
                    if (_minVy < -13f) { StoryFX.Hurt((-_minVy - 13f) * 5f); StoryFX.Shake(0.12f, 0.35f); AudioLibrary.Play2D("Jungle/sfx_twig_snap", 0.5f, 0.6f, 0.7f); }
                    _minVy = 0f;
                }
            }
            else _minVy = 0f;

            // ---- dying torch ----
            var tb = TorchBattery.I; var eq = FindTorch();
            bool on = eq != null && eq.TorchOn;
            _buzz.volume = Mathf.MoveTowards(_buzz.volume, tb != null && on && tb.charge < 0.12f ? 0.12f : 0f, dt);
            if (tb != null)
            {
                if (tb.charge <= 0f && !_torchDead) { _torchDead = true; AudioLibrary.Play2D("Interactions/sfx_torch_click", 0.7f, 0.8f, 0.85f); }
                if (tb.charge > 0.05f) _torchDead = false;
            }

            if (_stats.IsDead && !_wasDead) { _breath.volume = 0f; _breath.Pause(); _breathOn = false; _buzz.volume = 0f; }
            _wasDead = _stats.IsDead;
        }

        PlayerEquipment _eq;
        PlayerEquipment FindTorch() { if (_eq == null) _eq = FindAnyObjectByType<PlayerEquipment>(); return _eq; }

        bool NearWarmLight(Vector3 p)
        {
            foreach (var l in _lights)
            {
                if (l == null || !l.isActiveAndEnabled || l.type != LightType.Point || l.intensity < 0.9f || l.range < 3f) continue;
                if (l.transform.IsChildOf(_fpc.transform)) continue;                         // not the torch
                if ((l.transform.position - p).sqrMagnitude < 4.5f * 4.5f) return true;
            }
            return false;
        }

        static Texture2D _cornerTex;
        static Texture2D CornerTexture()
        {
            if (_cornerTex != null) return _cornerTex;
            const int n = 128; _cornerTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x / (n - 1f) * 2f - 1f, dy = y / (n - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0.72f, 1f, r) * 255));
                }
            _cornerTex.SetPixels32(px); _cornerTex.Apply(); return _cornerTex;
        }

        static Texture2D _edgeTex;
        static Texture2D EdgeTexture()
        {
            if (_edgeTex != null) return _edgeTex;
            const int n = 128; _edgeTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x / (n - 1f) * 2f - 1f, dy = y / (n - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0.45f, 1f, r) * 255));
                }
            _edgeTex.SetPixels32(px); _edgeTex.Apply(); return _edgeTex;
        }

        void StartBreath()
        {
            _breathOn = true;
            if (_breath.clip == null) return;
            if (_breathRec && _breath.clip.loadState == AudioDataLoadState.Loaded)
                _breath.time = Random.Range(0f, Mathf.Max(0f, _breath.clip.length - 4f));
            _breath.volume = Mathf.Max(_breath.volume, 0.3f);   // audible straight away, then ramps up
            if (_breath.isPlaying) _breath.UnPause(); else { _breath.UnPause(); if (!_breath.isPlaying) _breath.Play(); }
        }
    }
}
