using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Cutscenes;
using Gamora.Player;
using Gamora.World;

namespace Gamora.UI
{
    /// <summary>
    /// Drives the Army Camp HUD: objectives, Fuel/Cable checklist, pickup toasts, storm countdown, and escape overlay.
    /// </summary>
    public class ArmyCampUI : MonoBehaviour
    {
        [SerializeField] Inventory.Inventory inventory;
        [SerializeField] PlayerEquipment equipment;
        [SerializeField] TowerEntranceGate towerGate;
        [SerializeField] HelicopterFinaleController finale;
        [SerializeField] Image fadeOverlay;
        [SerializeField] TMP_Text objectiveText;
        [SerializeField] GameObject messagePanel;
        [SerializeField] TMP_Text messageText;
        [SerializeField] GameObject toastPanel;
        [SerializeField] TMP_Text toastText;
        [SerializeField] GameObject stormBanner;
        [SerializeField] TMP_Text stormText;
        [SerializeField] GameObject victoryPanel;
        [SerializeField] float fadeDuration = 1.6f;

        readonly List<string> _toasts = new();
        Coroutine _msgRoutine;
        Coroutine _toastRoutine;

        void Start()
        {
            if (fadeOverlay != null) StartCoroutine(FadeInRoutine());
            if (messagePanel != null) messagePanel.SetActive(false);
            if (toastPanel != null) toastPanel.SetActive(false);
            if (stormBanner != null) stormBanner.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            RefreshObjective();
        }

        void OnEnable()
        {
            if (inventory != null) inventory.OnInventoryChanged += RefreshObjective;
            if (equipment != null) equipment.OnRadioMessage += ShowMessage;
            if (towerGate != null) towerGate.OnGateMessage += ShowMessage;
            if (finale != null)
            {
                finale.OnFinaleStateChanged += HandleFinaleChanged;
                finale.OnTimerUpdated += HandleTimer;
                finale.OnEscaped += HandleEscaped;
                finale.OnExtractionFailed += HandleFailed;
            }
            LootContainer.OnAnyItemLooted += HandleLoot;
            PickupItem.OnAnyItemPickedUp += HandleLoot;
        }

        void OnDisable()
        {
            if (inventory != null) inventory.OnInventoryChanged -= RefreshObjective;
            if (equipment != null) equipment.OnRadioMessage -= ShowMessage;
            if (towerGate != null) towerGate.OnGateMessage -= ShowMessage;
            if (finale != null)
            {
                finale.OnFinaleStateChanged -= HandleFinaleChanged;
                finale.OnTimerUpdated -= HandleTimer;
                finale.OnEscaped -= HandleEscaped;
                finale.OnExtractionFailed -= HandleFailed;
            }
            LootContainer.OnAnyItemLooted -= HandleLoot;
            PickupItem.OnAnyItemPickedUp -= HandleLoot;
        }

        void HandleFinaleChanged(bool active)
        {
            if (stormBanner != null) stormBanner.SetActive(active);
            RefreshObjective();
        }

        void HandleTimer(float remaining)
        {
            if (stormText == null) return;
            int secs = Mathf.CeilToInt(remaining);
            stormText.text = finale != null && finale.HelicopterLanded
                ? "RESCUE HELICOPTER ON HELIPAD — BOARD NOW!"
                : $"STORM EXTRACTION INBOUND  |  {secs}s  — REACH THE HELIPAD";
        }

        void HandleEscaped()
        {
            if (stormBanner != null) stormBanner.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(true);
            RefreshObjective();
        }

        void HandleFailed()
        {
            if (stormBanner != null) stormBanner.SetActive(false);
            if (victoryPanel != null)
            {
                var txt = victoryPanel.GetComponentInChildren<TMP_Text>(true);
                if (txt != null)
                    txt.text = "EXTRACTION MISSED\n<size=22><color=#F4ECE0>The storm overwhelmed the helipad. Retrying storm run...</color></size>";
                victoryPanel.SetActive(true);
            }
            StartCoroutine(RetryStormRoutine());
        }

        IEnumerator RetryStormRoutine()
        {
            yield return new WaitForSeconds(3.0f);
            UnityEngine.SceneManagement.SceneManager.LoadScene("ArmyCamp");
        }

        void HandleLoot(string itemId, int count)
        {
            string label = itemId switch
            {
                "fuel"        => "Fuel Can",
                "power_cable" => "Power Cable",
                "med_pack"    => "Military Med Pack [2]",
                "bandage"     => "Bandage [1]",
                "energy_drink"=> "Energy Drink [3]",
                "apple"       => "Apple",
                "cloth_scrap" => "Cloth Scrap",
                _             => itemId
            };
            _toasts.Add($"+{count} {label}");
            if (_toasts.Count > 4) _toasts.RemoveAt(0);
            if (toastText != null)
            {
                toastText.text = string.Join("\n", _toasts);
                if (toastPanel != null) toastPanel.SetActive(true);
                if (_toastRoutine != null) StopCoroutine(_toastRoutine);
                _toastRoutine = StartCoroutine(ClearToasts());
            }
            RefreshObjective();
        }

        void RefreshObjective()
        {
            if (objectiveText == null) return;
            if (QuestState.Escaped)
            {
                objectiveText.text = "MISSION COMPLETE\nYou escaped the island!";
                return;
            }
            if (finale != null && finale.FinaleActive)
            {
                objectiveText.text = "OBJECTIVE\nBoard the Rescue Helicopter at the Helipad!";
                return;
            }

            bool hasFuel = (inventory != null && inventory.Has("fuel")) || QuestState.HasFuel;
            bool hasCable = (inventory != null && inventory.Has("power_cable")) || QuestState.HasPowerCable;
            if (!hasFuel || !hasCable)
                objectiveText.text = $"OBJECTIVE\nCross the bridge & search the Supply Shed\n<size=14><color=#B6C2C4>Fuel: {(hasFuel ? "OK" : "0/1")}   Power Cable: {(hasCable ? "OK" : "0/1")}   [F] Torch  [R] Radio</color></size>";
            else
                objectiveText.text = "OBJECTIVE\nHead north to the Tower Site\n<size=14><color=#B6C2C4>Follow the north trail to repair the Radio Tower</color></size>";
        }

        public void ShowMessage(string text)
        {
            if (messageText == null) return;
            if (_msgRoutine != null) StopCoroutine(_msgRoutine);
            if (string.IsNullOrEmpty(text))
            {
                messageText.text = string.Empty;
                if (messagePanel != null) messagePanel.SetActive(false);
                return;
            }
            if (messagePanel != null) messagePanel.SetActive(true);
            _msgRoutine = StartCoroutine(ShowMsgRoutine(text));
        }

        IEnumerator ShowMsgRoutine(string text)
        {
            messageText.text = text;
            yield return new WaitForSeconds(4.5f);
            messageText.text = string.Empty;
            if (messagePanel != null) messagePanel.SetActive(false);
        }

        IEnumerator ClearToasts()
        {
            yield return new WaitForSeconds(4.0f);
            _toasts.Clear();
            if (toastText != null) toastText.text = string.Empty;
            if (toastPanel != null) toastPanel.SetActive(false);
        }

        IEnumerator FadeInRoutine()
        {
            fadeOverlay.gameObject.SetActive(true);
            Color c = GamoraPalette.FadeBlack;
            c.a = 1f;
            fadeOverlay.color = c;
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.deltaTime;
                c.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeDuration));
                fadeOverlay.color = c;
                yield return null;
            }
            fadeOverlay.gameObject.SetActive(false);
        }
    }
}
