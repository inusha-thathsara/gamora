using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Gamora.Player;

namespace Gamora.UI
{
    /// <summary>
    /// Drives the 3 survival bars (Health, Stamina, Hunger), styled interaction prompt pill, and quick-use hotkeys.
    /// </summary>
    public class SurvivalHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] PlayerStats stats;
        [SerializeField] Interactor interactor;
        [SerializeField] Inventory.Inventory inventory;

        [Header("Bars")]
        [SerializeField] Slider healthBar;
        [SerializeField] Slider staminaBar;
        [SerializeField] Slider hungerBar;

        [Header("Prompt")]
        [SerializeField] GameObject promptContainer;
        [SerializeField] TMP_Text promptText;

        void OnEnable()
        {
            if (stats != null) stats.OnStatsChanged += RefreshBars;
            if (interactor != null) interactor.OnPromptChanged += RefreshPrompt;
            RefreshBars();
            RefreshPrompt(string.Empty);
        }

        void OnDisable()
        {
            if (stats != null) stats.OnStatsChanged -= RefreshBars;
            if (interactor != null) interactor.OnPromptChanged -= RefreshPrompt;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || inventory == null || stats == null) return;

            if (kb.digit1Key.wasPressedThisFrame) inventory.UseConsumable("bandage", stats);
            if (kb.digit2Key.wasPressedThisFrame) inventory.UseConsumable("med_pack", stats);
            if (kb.digit3Key.wasPressedThisFrame) inventory.UseConsumable("energy_drink", stats);
            if (kb.digit4Key.wasPressedThisFrame) inventory.UseConsumable("island_feast", stats);
        }

        void RefreshBars()
        {
            if (stats == null) return;
            if (healthBar != null) healthBar.value = stats.Health / stats.MaxHealth;
            if (staminaBar != null) staminaBar.value = stats.Stamina / stats.MaxStamina;
            if (hungerBar != null) hungerBar.value = stats.Hunger / stats.MaxHunger;
        }

        void RefreshPrompt(string text)
        {
            bool visible = !string.IsNullOrEmpty(text);
            if (promptText != null) promptText.text = text;
            if (promptContainer != null) promptContainer.SetActive(visible);
            else if (promptText != null) promptText.gameObject.SetActive(visible);
        }
    }
}
