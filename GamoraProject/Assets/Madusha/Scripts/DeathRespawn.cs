using System.Collections;
using System.Reflection;
using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// When health reaches 0: fade to red/black "You died...", then respawn at the last checkpoint
    /// with health and stamina restored. Works with the team's PlayerStats WITHOUT changing it.
    /// Checkpoints: the start, the cave entrance, resting at the campfire, the opened crystal door.
    /// </summary>
    public class DeathRespawn : MonoBehaviour
    {
        public static DeathRespawn I { get; private set; }
        public PlayerStats stats;
        public float respawnHealthPercent = 0.75f;
        [Tooltip("If the player falls below this height (off the map), bring them back to the checkpoint.")]
        public float fallY = -30f;

        Vector3 _checkpoint; Quaternion _checkpointRot;
        bool _busy;

        void Awake() { I = this; }

        void Start()
        {
            if (stats == null) stats = FindAnyObjectByType<PlayerStats>();
            if (stats == null) return;
            SetCheckpoint(stats.transform.position, stats.transform.rotation);
            stats.OnPlayerDied += OnDied;
        }
        void OnDestroy() { if (stats != null) stats.OnPlayerDied -= OnDied; }

        public void SetCheckpoint(Vector3 pos, Quaternion rot) { _checkpoint = pos + Vector3.up * 0.2f; _checkpointRot = rot; }
        public void SetCheckpointHere() { if (stats) SetCheckpoint(stats.transform.position, stats.transform.rotation); }

        void OnDied() { if (!_busy) StartCoroutine(DeathRoutine()); }

        void Update()
        {
            if (!_busy && stats != null && !stats.IsDead && stats.transform.position.y < fallY) StartCoroutine(FallRoutine());
        }

        IEnumerator FallRoutine()
        {
            _busy = true;
            var fx = MadushaScreenFX.I;
            yield return fx.FadeTo(1f, 0.3f, Color.black);
            var cc = stats.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            stats.transform.SetPositionAndRotation(_checkpoint, _checkpointRot);
            if (cc) cc.enabled = true;
            yield return new WaitForSeconds(0.4f);
            yield return fx.FadeTo(0f, 0.8f, Color.black);
            fx.Message("You can't go that way.", 2f);
            _busy = false;
        }

        IEnumerator DeathRoutine()
        {
            _busy = true;
            var fx = MadushaScreenFX.I;
            yield return fx.FadeTo(0.85f, 0.4f, new Color(0.35f, 0f, 0f));
            fx.Message("You died...", 2.5f);
            yield return new WaitForSeconds(1.2f);
            yield return fx.FadeTo(1f, 0.8f, Color.black);

            // move the player back
            var cc = stats.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            stats.transform.SetPositionAndRotation(_checkpoint, _checkpointRot);
            if (cc) cc.enabled = true;

            // bring PlayerStats back to life without editing the team's script
            SetAutoProp(stats, "IsDead", false);
            SetAutoProp(stats, "Health", stats.MaxHealth * respawnHealthPercent);
            if (stats.Hunger < stats.MaxHunger * 0.5f) SetAutoProp(stats, "Hunger", stats.MaxHunger * 0.5f);
            stats.RestoreStamina(999f);
            stats.Heal(0.01f);                    // fires OnStatsChanged so the HUD bars refresh

            yield return new WaitForSeconds(0.8f);
            yield return fx.FadeTo(0f, 1.2f, Color.black);
            fx.Message("You wake up, aching... be more careful.", 2.5f);
            _busy = false;
        }

        static void SetAutoProp(object target, string prop, object value)
        {
            var f = target.GetType().GetField($"<{prop}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) f.SetValue(target, value);
            else Debug.LogWarning($"DeathRespawn: couldn't reset {prop} on PlayerStats.");
        }
    }
}
