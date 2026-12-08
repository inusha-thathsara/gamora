using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Keeps the team's survival stats fair (their PlayerStats is not changed - only its public Heal / RestoreHunger are used):
    /// - nothing drains while you can't play: cutscenes, the radio tuner, a note, the map, the bag;
    /// - hunger alone can't kill you: starving stops at 10 health, with a reminder to eat ([Tab]);
    /// - a warning when health gets low.
    /// </summary>
    public class VitalsGuard : MonoBehaviour
    {
        PlayerStats _stats; FirstPersonController _fpc; Gamora.World.TowerRepairController _tower;
        float _lastHealth, _lastHunger, _nextWarn; bool _had;

        void Start()
        {
            _stats = FindAnyObjectByType<PlayerStats>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _tower = FindAnyObjectByType<Gamora.World.TowerRepairController>();
        }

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
            // starving can hurt, but not kill
            if (_stats.Hunger <= 0.01f && _stats.Health < 10f) _stats.Heal(10f - _stats.Health);
            if (!paused && Time.time > _nextWarn && (_stats.Hunger < 12f || _stats.Health < 25f))
            {
                _nextWarn = Time.time + 25f;
                MadushaScreenFX.I.Message(MadushaUI.Keys(_stats.Hunger < 12f ? "You're starving - eat something from your bag  [Tab]" : "You're badly hurt - use a bandage or med pack  [Tab]"), 3f);
            }
            _lastHealth = _stats.Health; _lastHunger = _stats.Hunger; _had = true;
        }
    }
}
