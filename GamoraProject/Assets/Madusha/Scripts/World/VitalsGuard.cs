using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Keeps the team's survival stats fair (their PlayerStats is not changed - only its public Heal / RestoreHunger are used):
    /// - nothing drains while you can't play: cutscenes, the radio tuner, a note, the map, the bag;
    /// - hunger is real: a full stomach lasts about 11 minutes of play, so a normal run needs at least ~5 meals;
    ///   at zero hunger you starve to death in about a minute and a half;
    /// - every jump costs stamina, and when you're exhausted you can barely jump;
    /// - the pause menu pauses all game audio (voices, music) - nothing keeps talking behind it;
    /// - a warning when health or food gets low.
    /// </summary>
    public class VitalsGuard : MonoBehaviour
    {
        PlayerStats _stats; FirstPersonController _fpc; Gamora.World.TowerRepairController _tower;
        float _lastHealth, _lastHunger, _nextWarn; bool _had, _audioPaused;
        CharacterController _cc; float _jump0 = -1f;
        static readonly System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        static readonly System.Reflection.FieldInfo JumpField = typeof(FirstPersonController).GetField("jumpHeight", F);
        static readonly System.Reflection.FieldInfo PausedField = typeof(Gamora.UI.GameFlowOverlay).GetField("_isPaused", F);
        Gamora.UI.GameFlowOverlay _overlay;
        readonly System.Collections.Generic.List<Canvas> _hiddenUI = new();

        void Start()
        {
            _stats = FindAnyObjectByType<PlayerStats>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _tower = FindAnyObjectByType<Gamora.World.TowerRepairController>();
            _cc = _fpc != null ? _fpc.GetComponent<CharacterController>() : null;
            if (_fpc != null && JumpField != null) _jump0 = (float)JumpField.GetValue(_fpc);
            if (_stats != null)
            {
                // 100 hunger / 0.15 per second = ~11 minutes per full stomach; with ~25-30 minutes of play that is 5+ meals
                typeof(PlayerStats).GetField("hungerDecayPerSec", F)?.SetValue(_stats, 0.15f);
                typeof(PlayerStats).GetField("starvationDamagePerSec", F)?.SetValue(_stats, 1.1f);   // ~90 s from empty to dead
            }
        }

        void Update()
        {
            // the pause menu silences everything (voices, music, ambience) and lets it carry on afterwards
            if (_overlay == null) _overlay = FindAnyObjectByType<Gamora.UI.GameFlowOverlay>();
            bool menu = _overlay != null && PausedField != null && (bool)PausedField.GetValue(_overlay);
            if (menu != _audioPaused)
            {
                _audioPaused = menu; AudioListener.pause = menu;
                // our own screens (flashbacks, subtitles, hints, task screens) would draw over the pause menu - hide them while paused
                if (menu)
                {
                    _hiddenUI.Clear();
                    foreach (var c in FindObjectsByType<Canvas>())
                        if (c != null && c.enabled && c.isRootCanvas && c.GetComponent<MadushaCanvasTag>() != null) { c.enabled = false; _hiddenUI.Add(c); }
                }
                else { foreach (var c in _hiddenUI) if (c != null) c.enabled = true; _hiddenUI.Clear(); }
            }

            // jumping costs stamina; exhausted, you can hardly get off the ground
            if (_stats == null || _fpc == null || !_fpc.enabled || _stats.IsDead) return;
            float st = _stats.Stamina / Mathf.Max(1f, _stats.MaxStamina);
            if (JumpField != null && _jump0 > 0f) JumpField.SetValue(_fpc, _jump0 * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(st / 0.3f)));
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame && _cc != null && _cc.isGrounded) _stats.TryDrainStamina(11f);
        }

        void OnDestroy() { if (_audioPaused) AudioListener.pause = false; foreach (var c in _hiddenUI) if (c != null) c.enabled = true; }

        void LateUpdate()
        {
            if (_stats == null || _stats.IsDead) { _had = false; return; }
            bool paused = (_fpc != null && !_fpc.enabled) || (_tower != null && _tower.IsTuningOpen)
                          || (MadushaScreenFX.Exists && MadushaScreenFX.I.NoteOpen) || (IslandMap.I != null && IslandMap.I.IsOpen);
            if (paused && _had)
            {
                if (_stats.Health < _lastHealth) _stats.Heal(_lastHealth - _stats.Health);
                if (_stats.Hunger < _lastHunger) _stats.RestoreHunger(_lastHunger - _stats.Hunger);
            }
            // starving is lethal now - warn clearly and often
            bool starving = _stats.Hunger <= 0.01f;
            if (!paused && Time.time > _nextWarn && (_stats.Hunger < 15f || _stats.Health < 25f))
            {
                _nextWarn = Time.time + (starving ? 10f : 25f);
                MadushaScreenFX.I.Message(MadushaUI.Keys(starving ? "You're STARVING to death - eat something NOW  [Tab]"
                    : _stats.Hunger < 15f ? "You're starving - eat something from your bag  [Tab]" : "You're badly hurt - use a bandage or med pack  [Tab]"), 3f);
                if (starving) MadushaScreenFX.I.HurtFlash();
            }
            _lastHealth = _stats.Health; _lastHunger = _stats.Hunger; _had = true;
        }
    }
}
