using System;
using UnityEngine;

namespace Gamora.Player
{
    /// <summary>
    /// Tracks Health, Stamina, and Hunger (no Anxiety bar per team revision).
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField] float maxHealth = 100f;
        [SerializeField] float starvationDamagePerSec = 2f;

        [Header("Stamina")]
        [SerializeField] float maxStamina = 100f;
        [SerializeField] float staminaRegenPerSec = 15f;
        [SerializeField] float staminaRegenDelay = 1.25f;

        [Header("Hunger")]
        [SerializeField] float maxHunger = 100f;
        [SerializeField] float hungerDecayPerSec = 0.25f;

        public float Health { get; private set; }
        public float Stamina { get; private set; }
        public float Hunger { get; private set; }
        public float MaxHealth => maxHealth;
        public float MaxStamina => maxStamina;
        public float MaxHunger => maxHunger;
        public bool IsDead { get; private set; }
        public bool CanSprint => !IsDead && Stamina > 5f;

        public event Action OnStatsChanged;
        public event Action OnPlayerDied;

        float _lastStaminaUseTime;

        void Awake()
        {
            if (Core.QuestState.HasSavedStats)
            {
                Health = Mathf.Clamp(Core.QuestState.SavedHealth, 1f, maxHealth);
                Stamina = Mathf.Clamp(Core.QuestState.SavedStamina, 0f, maxStamina);
                Hunger = Mathf.Clamp(Core.QuestState.SavedHunger, 0f, maxHunger);
            }
            else
            {
                Health = maxHealth;
                Stamina = maxStamina;
                Hunger = maxHunger;
            }
        }

        void Update()
        {
            if (IsDead) return;

            bool changed = false;

            if (Hunger > 0f)
            {
                Hunger = Mathf.Max(0f, Hunger - hungerDecayPerSec * Time.deltaTime);
                changed = true;
            }
            else
            {
                TakeDamage(starvationDamagePerSec * Time.deltaTime);
            }

            if (Time.time - _lastStaminaUseTime >= staminaRegenDelay && Stamina < maxStamina)
            {
                Stamina = Mathf.Min(maxStamina, Stamina + staminaRegenPerSec * Time.deltaTime);
                changed = true;
            }

            if (changed) OnStatsChanged?.Invoke();
        }

        public bool TryDrainStamina(float amount)
        {
            if (IsDead || Stamina <= 0f) return false;
            Stamina = Mathf.Max(0f, Stamina - amount);
            _lastStaminaUseTime = Time.time;
            OnStatsChanged?.Invoke();
            return Stamina > 0f;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Health = Mathf.Max(0f, Health - amount);
            OnStatsChanged?.Invoke();
            if (Health <= 0f)
            {
                IsDead = true;
                OnPlayerDied?.Invoke();
            }
        }

        /// <summary>
        /// Immediately kills the player (e.g., falling off a bridge or leaving map bounds).
        /// </summary>
        public void Kill()
        {
            if (IsDead) return;
            Health = 0f;
            IsDead = true;
            OnStatsChanged?.Invoke();
            OnPlayerDied?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Health = Mathf.Min(maxHealth, Health + amount);
            OnStatsChanged?.Invoke();
        }

        public void RestoreStamina(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Stamina = Mathf.Min(maxStamina, Stamina + amount);
            OnStatsChanged?.Invoke();
        }

        public void RestoreHunger(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Hunger = Mathf.Min(maxHunger, Hunger + amount);
            OnStatsChanged?.Invoke();
        }
    }
}
