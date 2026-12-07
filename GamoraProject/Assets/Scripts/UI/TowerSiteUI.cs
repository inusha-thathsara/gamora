using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.World;

namespace Gamora.UI
{
    /// <summary>
    /// Drives TowerSite.unity HUD: fade-in, 5-step repair objective tracker, status banners,
    /// and the interactive Military Radio Frequency Tuner modal.
    /// </summary>
    public class TowerSiteUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] TowerRepairController repairController;
        [SerializeField] ArmyCampReturnGate returnGate;
        [SerializeField] Image fadeOverlay;
        [SerializeField] TMP_Text objectiveText;
        [SerializeField] GameObject messagePanel;
        [SerializeField] TMP_Text messageText;
        [SerializeField] float fadeDuration = 1.4f;

        [Header("Radio Frequency Tuner UI")]
        [SerializeField] GameObject tunerPanel;
        [SerializeField] Slider frequencySlider;
        [SerializeField] Slider signalStrengthBar;
        [SerializeField] TMP_Text frequencyReadoutText;
        [SerializeField] Button confirmButton;
        [SerializeField] Button cancelButton;

        Coroutine _msgRoutine;

        void Start()
        {
            if (fadeOverlay != null) StartCoroutine(FadeInRoutine());
            if (messagePanel != null) messagePanel.SetActive(false);
            if (tunerPanel != null) tunerPanel.SetActive(false);

            if (frequencySlider != null)
            {
                frequencySlider.minValue = 118.0f;
                frequencySlider.maxValue = 156.0f;
                frequencySlider.value = 124.5f;
                frequencySlider.onValueChanged.AddListener(OnFrequencyChanged);
                OnFrequencyChanged(frequencySlider.value);
            }
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirmClicked);
            if (cancelButton != null) cancelButton.onClick.AddListener(OnCancelClicked);

            RefreshObjective(repairController != null ? repairController.CurrentStep : TowerRepairStep.RefuelGenerator);
        }

        void OnEnable()
        {
            if (repairController != null)
            {
                repairController.OnStepChanged += RefreshObjective;
                repairController.OnStatusMessage += ShowMessage;
                repairController.OnOpenRadioTuner += OpenTuner;
                repairController.OnCloseRadioTuner += CloseTunerUI;
            }
            if (returnGate != null) returnGate.OnGateMessage += ShowMessage;
        }

        void OnDisable()
        {
            if (repairController != null)
            {
                repairController.OnStepChanged -= RefreshObjective;
                repairController.OnStatusMessage -= ShowMessage;
                repairController.OnOpenRadioTuner -= OpenTuner;
                repairController.OnCloseRadioTuner -= CloseTunerUI;
            }
            if (returnGate != null) returnGate.OnGateMessage -= ShowMessage;
        }

        void OpenTuner()
        {
            if (tunerPanel != null) tunerPanel.SetActive(true);
            if (frequencySlider != null) OnFrequencyChanged(frequencySlider.value);
        }

        void CloseTunerUI()
        {
            if (tunerPanel != null) tunerPanel.SetActive(false);
        }

        void OnFrequencyChanged(float val)
        {
            float target = repairController != null ? repairController.TargetFrequency : 142.8f;
            float diff = Mathf.Abs(val - target);
            float strength = Mathf.Clamp01(1f - diff / 8.0f);
            bool locked = diff <= 0.65f;

            if (frequencyReadoutText != null)
            {
                string lockTag = locked ? "<color=#6FB359>SIGNAL LOCKED</color>" : "<color=#E6B84C>SEARCHING...</color>";
                frequencyReadoutText.text = $"MILITARY RADIO TUNER\n<size=32>{val:0.0} MHz</size>   (Target: {target:0.0} MHz)\n<size=18>{lockTag}</size>";
            }
            if (signalStrengthBar != null) signalStrengthBar.value = strength;
            if (confirmButton != null) confirmButton.interactable = locked;
        }

        void OnConfirmClicked()
        {
            if (tunerPanel != null) tunerPanel.SetActive(false);
            repairController?.CompleteFrequencyTuning();
        }

        void OnCancelClicked()
        {
            if (tunerPanel != null) tunerPanel.SetActive(false);
            repairController?.CancelFrequencyTuning();
        }

        void RefreshObjective(TowerRepairStep step)
        {
            if (objectiveText == null) return;
            objectiveText.text = step switch
            {
                TowerRepairStep.RefuelGenerator   => "OBJECTIVE (1/5)\nRefuel the Diesel Generator\n<size=14><color=#B6C2C4>Approach the olive Generator and press [E]</color></size>",
                TowerRepairStep.ConnectPowerCable => "OBJECTIVE (2/5)\nConnect the Official Power Cable\n<size=14><color=#B6C2C4>Interact with the Generator [E] to link power</color></size>",
                TowerRepairStep.FixShortCircuit   => "OBJECTIVE (3/5)\nFix Short Circuit with the Fuse\n<size=14><color=#B6C2C4>Insert Fuse at the sparking Breaker Box [E]</color></size>",
                TowerRepairStep.TuneFrequency     => "OBJECTIVE (4/5)\nTune Military Radio to 142.8 MHz\n<size=14><color=#B6C2C4>Use the Radio Control Console [E]</color></size>",
                TowerRepairStep.ActivateTower     => "OBJECTIVE (5/5)\nActivate Distress Tower\n<size=14><color=#B6C2C4>Press the red Activation Button on the Console [E]</color></size>",
                _                                 => "SIGNAL TRANSMITTED!\nSprint down the south trail to Army Camp Helipad!"
            };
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
