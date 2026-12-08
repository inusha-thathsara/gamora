using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.UI
{
    /// <summary>
    /// Drives TowerSite.unity HUD: fade-in, 5-step repair objective tracker, status banners,
    /// interaction prompt, and the Military Radio Frequency Tuner modal.
    ///
    /// Tuner controls (when modal is open):
    ///   Left / Right arrow  — tune frequency slowly
    ///   A / D               — tune frequency slowly (gamepad-style)
    ///   Mouse scroll wheel  — tune frequency quickly
    ///   LOCK SIGNAL button  — confirm once signal is locked (green)
    ///   CANCEL button       — close without confirming
    /// </summary>
    public class TowerSiteUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] TowerRepairController repairController;
        [SerializeField] ArmyCampReturnGate returnGate;
        [SerializeField] Interactor interactor;
        [SerializeField] Image fadeOverlay;
        [SerializeField] TMP_Text objectiveText;
        [SerializeField] GameObject messagePanel;
        [SerializeField] TMP_Text messageText;
        [SerializeField] float fadeDuration = 1.4f;

        [Header("Interaction Prompt")]
        [SerializeField] GameObject interactPromptContainer;
        [SerializeField] TMP_Text interactPromptText;

        [Header("Radio Frequency Tuner UI")]
        [SerializeField] GameObject tunerPanel;
        [SerializeField] Slider frequencySlider;
        [SerializeField] Slider signalStrengthBar;
        [SerializeField] TMP_Text frequencyReadoutText;
        [SerializeField] Button confirmButton;
        [SerializeField] Button cancelButton;

        // Keyboard / scroll tuning speed
        const float KeyTuneSpeed   = 6f;    // MHz per second held
        const float ScrollTuneStep = 0.5f;  // MHz per scroll tick

        bool _tunerOpen;
        Coroutine _msgRoutine;
        TMP_Text _confirmLabel;
        TMP_Text _cancelLabel;

        // ── Lifecycle ────────────────────────────────────────────────────

        void Start()
        {
            if (fadeOverlay != null) StartCoroutine(FadeInRoutine());
            if (messagePanel != null) messagePanel.SetActive(false);
            if (tunerPanel   != null) tunerPanel.SetActive(false);

            if (interactor == null)
                interactor = FindAnyObjectByType<Interactor>();

            SetupFrequencySlider();
            SetupButtons();
            EnsureSliderHandle();

            if (interactPromptContainer != null) interactPromptContainer.SetActive(false);

            RefreshObjective(repairController != null
                ? repairController.CurrentStep
                : TowerRepairStep.RefuelGenerator);

            SubscribeInteractor();
        }

        void OnEnable()
        {
            if (repairController != null)
            {
                repairController.OnStepChanged    += RefreshObjective;
                repairController.OnStatusMessage  += ShowMessage;
                repairController.OnOpenRadioTuner += OpenTuner;
                repairController.OnCloseRadioTuner+= CloseTunerUI;
            }
            if (returnGate != null) returnGate.OnGateMessage += ShowMessage;
            if (interactor != null) interactor.OnPromptChanged += RefreshInteractPrompt;
        }

        void OnDisable()
        {
            if (repairController != null)
            {
                repairController.OnStepChanged    -= RefreshObjective;
                repairController.OnStatusMessage  -= ShowMessage;
                repairController.OnOpenRadioTuner -= OpenTuner;
                repairController.OnCloseRadioTuner-= CloseTunerUI;
            }
            if (returnGate != null) returnGate.OnGateMessage -= ShowMessage;
            if (interactor != null) interactor.OnPromptChanged -= RefreshInteractPrompt;
        }

        void Update()
        {
            if (!_tunerOpen || frequencySlider == null) return;

            float delta = 0f;

            // Arrow keys / A-D
            if (Input.GetKey(KeyCode.LeftArrow)  || Input.GetKey(KeyCode.A))
                delta -= KeyTuneSpeed * Time.unscaledDeltaTime;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D))
                delta += KeyTuneSpeed * Time.unscaledDeltaTime;

            // Mouse scroll wheel
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
                delta += scroll * ScrollTuneStep * 10f;

            if (Mathf.Abs(delta) > 0.0001f)
            {
                frequencySlider.value = Mathf.Clamp(
                    frequencySlider.value + delta,
                    frequencySlider.minValue,
                    frequencySlider.maxValue);
            }
        }

        // ── Setup helpers ─────────────────────────────────────────────────

        void SetupFrequencySlider()
        {
            if (frequencySlider == null) return;
            frequencySlider.minValue  = 118.0f;
            frequencySlider.maxValue  = 156.0f;
            frequencySlider.value     = 124.5f;
            frequencySlider.wholeNumbers = false;
            frequencySlider.onValueChanged.AddListener(OnFrequencyChanged);
            OnFrequencyChanged(frequencySlider.value);
        }

        void SetupButtons()
        {
            if (confirmButton != null)
            {
                confirmButton.onClick.AddListener(OnConfirmClicked);
                _confirmLabel = confirmButton.GetComponentInChildren<TMP_Text>();
                SetButtonStyle(confirmButton, new Color(0.17f, 0.52f, 0.22f), "LOCK SIGNAL");
            }
            if (cancelButton != null)
            {
                cancelButton.onClick.AddListener(OnCancelClicked);
                _cancelLabel = cancelButton.GetComponentInChildren<TMP_Text>();
                SetButtonStyle(cancelButton, new Color(0.22f, 0.25f, 0.28f), "CANCEL");
            }
        }

        static void SetButtonStyle(Button btn, Color bg, string label)
        {
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = bg;

            var txt = btn.GetComponentInChildren<TMP_Text>();
            if (txt != null)
            {
                txt.text      = label;
                txt.fontSize  = 20;
                txt.fontStyle = TMPro.FontStyles.Bold;
                txt.color     = Color.white;
                txt.alignment = TMPro.TextAlignmentOptions.Center;
            }

            // Ensure RectTransform covers the button
            var rt = txt != null ? txt.GetComponent<RectTransform>() : null;
            if (rt != null)
            {
                rt.anchorMin        = Vector2.zero;
                rt.anchorMax        = Vector2.one;
                rt.offsetMin        = Vector2.zero;
                rt.offsetMax        = Vector2.zero;
            }
        }

        /// <summary>
        /// If the FrequencySlider has no Handle RectTransform, build one at runtime
        /// so the player can drag it. Also rebuilds the fill rect path if needed.
        /// </summary>
        void EnsureSliderHandle()
        {
            if (frequencySlider == null) return;

            // Fix slider direction
            frequencySlider.direction = Slider.Direction.LeftToRight;

            // ── Handle ───────────────────────────────────────────────────
            if (frequencySlider.handleRect == null)
            {
                // Create: SliderArea > Handle
                var areaGO = new GameObject("Handle Slide Area");
                areaGO.transform.SetParent(frequencySlider.transform, false);
                var areaRT = areaGO.AddComponent<RectTransform>();
                areaRT.anchorMin  = new Vector2(0f, 0f);
                areaRT.anchorMax  = new Vector2(1f, 1f);
                areaRT.sizeDelta  = new Vector2(-20f, 0f);
                areaRT.offsetMin  = new Vector2(10f, 0f);
                areaRT.offsetMax  = new Vector2(-10f, 0f);

                var handleGO = new GameObject("Handle");
                handleGO.transform.SetParent(areaGO.transform, false);
                var handleRT = handleGO.AddComponent<RectTransform>();
                handleRT.sizeDelta = new Vector2(24f, 36f);

                var handleImg = handleGO.AddComponent<Image>();
                handleImg.color = new Color(0.95f, 0.72f, 0.18f); // amber handle

                frequencySlider.handleRect = handleRT;
            }

            // ── Fill ─────────────────────────────────────────────────────
            if (frequencySlider.fillRect == null)
            {
                // Look for existing FillArea > Fill hierarchy
                var fillAreaT = frequencySlider.transform.Find("Fill Area");
                if (fillAreaT != null)
                {
                    var fillT = fillAreaT.Find("Fill");
                    if (fillT != null)
                        frequencySlider.fillRect = fillT.GetComponent<RectTransform>();
                }
            }

            // Apply fill colour (amber bar)
            if (frequencySlider.fillRect != null)
            {
                var fillImg = frequencySlider.fillRect.GetComponent<Image>();
                if (fillImg == null) fillImg = frequencySlider.fillRect.gameObject.AddComponent<Image>();
                fillImg.color = new Color(1f, 0.65f, 0.1f, 0.9f);
            }

            // Rebuild so Unity lays out the handle at the correct position
            frequencySlider.value = frequencySlider.minValue +
                (frequencySlider.maxValue - frequencySlider.minValue) * 0.17f; // ≈124.5 MHz
        }

        // ── Interactor prompt ────────────────────────────────────────────

        void SubscribeInteractor()
        {
            if (interactor != null)
                interactor.OnPromptChanged += RefreshInteractPrompt;
        }

        void RefreshInteractPrompt(string prompt)
        {
            if (interactPromptText != null) interactPromptText.text = prompt;
            bool visible = !string.IsNullOrEmpty(prompt);
            if (interactPromptContainer != null)
                interactPromptContainer.SetActive(visible);
            else if (interactPromptText != null)
                interactPromptText.gameObject.SetActive(visible);
        }

        // ── Tuner open / close ───────────────────────────────────────────

        void OpenTuner()
        {
            _tunerOpen = true;
            if (tunerPanel != null) tunerPanel.SetActive(true);
            EnsureSliderHandle();
            if (frequencySlider != null) OnFrequencyChanged(frequencySlider.value);
            ShowTunerHint();
        }

        void CloseTunerUI()
        {
            _tunerOpen = false;
            if (tunerPanel != null) tunerPanel.SetActive(false);
        }

        void ShowTunerHint()
        {
            // Update readout to include keyboard hint
            if (frequencyReadoutText != null)
            {
                float target = repairController != null ? repairController.TargetFrequency : 142.8f;
                float val    = frequencySlider  != null ? frequencySlider.value : 124.5f;
                float diff   = Mathf.Abs(val - target);
                bool  locked = diff <= 0.65f;
                string lockTag = locked
                    ? "<color=#6FB359>SIGNAL LOCKED</color>"
                    : "<color=#E6B84C>SEARCHING...</color>";
                frequencyReadoutText.text =
                    $"MILITARY RADIO TUNER\n" +
                    $"<size=32>{val:0.0} MHz</size>   (Target: {target:0.0} MHz)\n" +
                    $"<size=18>{lockTag}</size>\n" +
                    $"<size=14><color=#8E9BAE>Use LEFT / RIGHT arrows or scroll wheel to tune</color></size>";
                if (confirmButton != null) confirmButton.interactable = locked;
            }
        }

        // ── Frequency change ─────────────────────────────────────────────

        void OnFrequencyChanged(float val)
        {
            float target  = repairController != null ? repairController.TargetFrequency : 142.8f;
            float diff    = Mathf.Abs(val - target);
            float strength= Mathf.Clamp01(1f - diff / 8.0f);
            bool  locked  = diff <= 0.65f;

            if (frequencyReadoutText != null)
            {
                string lockTag = locked
                    ? "<color=#6FB359>SIGNAL LOCKED</color>"
                    : "<color=#E6B84C>SEARCHING...</color>";
                frequencyReadoutText.text =
                    $"MILITARY RADIO TUNER\n" +
                    $"<size=32>{val:0.0} MHz</size>   (Target: {target:0.0} MHz)\n" +
                    $"<size=18>{lockTag}</size>\n" +
                    $"<size=14><color=#8E9BAE>LEFT/RIGHT arrows or scroll wheel to tune</color></size>";
            }

            if (signalStrengthBar != null) signalStrengthBar.value = strength;

            if (confirmButton != null)
            {
                confirmButton.interactable = locked;
                // Visual feedback: button pulses green when locked
                var img = confirmButton.GetComponent<Image>();
                if (img != null)
                    img.color = locked
                        ? new Color(0.17f, 0.70f, 0.22f)
                        : new Color(0.17f, 0.35f, 0.20f);
            }
        }

        void OnConfirmClicked()
        {
            CloseTunerUI();
            repairController?.CompleteFrequencyTuning();
        }

        void OnCancelClicked()
        {
            CloseTunerUI();
            repairController?.CancelFrequencyTuning();
        }

        // ── Objective panel ──────────────────────────────────────────────

        void RefreshObjective(TowerRepairStep step)
        {
            if (objectiveText == null) return;

            int stepIndex = (int)step;
            var dots = new StringBuilder("<size=15>");
            for (int i = 0; i < 5; i++)
            {
                if (i < stepIndex)       dots.Append("<color=#6FB359>[X]</color> ");
                else if (i == stepIndex) dots.Append("<color=#F2A93B>[*]</color> ");
                else                     dots.Append("<color=#4A555A>[ ]</color> ");
            }
            dots.Append("</size>\n");

            string body = step switch
            {
                TowerRepairStep.RefuelGenerator   => "OBJECTIVE (1/5)\nRefuel the Diesel Generator\n<size=14><color=#B6C2C4>Approach the Generator and press [E]</color></size>",
                TowerRepairStep.ConnectPowerCable => "OBJECTIVE (2/5)\nConnect the Power Cable\n<size=14><color=#B6C2C4>Interact with the Generator [E] again</color></size>",
                TowerRepairStep.FixShortCircuit   => "OBJECTIVE (3/5)\nFix Short Circuit\n<size=14><color=#B6C2C4>Insert Fuse at the sparking Breaker Box [E]</color></size>",
                TowerRepairStep.TuneFrequency     => "OBJECTIVE (4/5)\nTune Military Radio to 142.8 MHz\n<size=14><color=#B6C2C4>Radio Console [E]  then LEFT/RIGHT to tune</color></size>",
                TowerRepairStep.ActivateTower     => "OBJECTIVE (5/5)\nActivate Distress Tower\n<size=14><color=#B6C2C4>Press Activation Button on Console [E]</color></size>",
                _                                 => "<color=#F2A93B>SIGNAL TRANSMITTED!</color>\nSprint south to Army Camp Helipad!"
            };

            objectiveText.text = dots.ToString() + body;
        }

        // ── Message banner ───────────────────────────────────────────────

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

        // ── Scene fade-in ────────────────────────────────────────────────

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
