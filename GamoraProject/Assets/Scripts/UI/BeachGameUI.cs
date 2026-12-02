using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.UI
{
    /// <summary>
    /// Handles Play-Mode wake-up fade (disabled in Edit Mode), styled objective card, pickup toasts, and radio banner.
    /// </summary>
    public class BeachGameUI : MonoBehaviour
    {
        [SerializeField] Inventory.Inventory inventory;
        [SerializeField] PlayerEquipment equipment;
        [SerializeField] JungleEntranceGate jungleGate;
        [SerializeField] Image fadeOverlay;
        [SerializeField] TMP_Text objectiveText;
        [SerializeField] TMP_Text messageText;
        [SerializeField] GameObject messagePanel;
        [SerializeField] TMP_Text toastText;
        [SerializeField] GameObject toastPanel;
        [SerializeField] float fadeDuration = 1.8f;

        readonly List<string> _recentToasts = new();
        Coroutine _msgRoutine;
        Coroutine _toastRoutine;

        void Start()
        {
            if (fadeOverlay != null) StartCoroutine(FadeInRoutine());
            if (messagePanel != null) messagePanel.SetActive(false);
            if (toastPanel != null) toastPanel.SetActive(false);
            RefreshObjective();
        }

        void OnEnable()
        {
            if (inventory != null) inventory.OnInventoryChanged += RefreshObjective;
            if (equipment != null) equipment.OnRadioMessage += ShowMessage;
            if (jungleGate != null) jungleGate.OnGateMessage += ShowMessage;
            LootContainer.OnAnyItemLooted += HandleItemLooted;
        }

        void OnDisable()
        {
            if (inventory != null) inventory.OnInventoryChanged -= RefreshObjective;
            if (equipment != null) equipment.OnRadioMessage -= ShowMessage;
            if (jungleGate != null) jungleGate.OnGateMessage -= ShowMessage;
            LootContainer.OnAnyItemLooted -= HandleItemLooted;
        }

        void HandleItemLooted(string itemId, int count)
        {
            string niceName = FormatItemName(itemId);
            _recentToasts.Add($"+{count} {niceName}");
            if (_recentToasts.Count > 4) _recentToasts.RemoveAt(0);

            if (toastText != null)
            {
                toastText.text = string.Join("\n", _recentToasts);
                if (toastPanel != null) toastPanel.SetActive(true);
                if (_toastRoutine != null) StopCoroutine(_toastRoutine);
                _toastRoutine = StartCoroutine(ClearToastsAfterDelay());
            }
        }

        static string FormatItemName(string id) => id switch
        {
            "torch"          => "Torch  [F]",
            "military_radio" => "Military Radio  [R]",
            "bandage"        => "Bandage  [1]",
            "med_pack"       => "Military Med Pack  [2]",
            "energy_drink"   => "Energy Drink  [3]",
            "apple"          => "Apple",
            "cloth_scrap"    => "Cloth Scrap",
            _                => id
        };

        void RefreshObjective()
        {
            if (objectiveText == null || inventory == null) return;
            bool hasTorch = inventory.Has("torch");
            bool hasRadio = inventory.Has("military_radio");

            if (!hasTorch || !hasRadio)
                objectiveText.text = "OBJECTIVE\nSearch the crash site crates";
            else
                objectiveText.text = "OBJECTIVE\nFollow the path into the Jungle\n<size=14><color=#B6C2C4>[F] Torch   [R] Military Radio</color></size>";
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
            _msgRoutine = StartCoroutine(ShowMessageRoutine(text));
        }

        IEnumerator ShowMessageRoutine(string text)
        {
            messageText.text = text;
            yield return new WaitForSeconds(4.5f);
            messageText.text = string.Empty;
            if (messagePanel != null) messagePanel.SetActive(false);
        }

        IEnumerator ClearToastsAfterDelay()
        {
            yield return new WaitForSeconds(4.0f);
            _recentToasts.Clear();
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
