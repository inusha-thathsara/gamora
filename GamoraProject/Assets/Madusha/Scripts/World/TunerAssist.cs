using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// Makes the team's radio frequency tuner (TowerSiteUI) easy to use without changing it:
    /// [A]/[D] or the arrow keys nudge the dial (hold to move faster), the dial "pulls in" when you get close
    /// to the rescue frequency, and [Enter] confirms once the signal is locked. A small hint shows the keys.
    /// </summary>
    public class TunerAssist : MonoBehaviour
    {
        TowerRepairController _ctrl; GameObject _tunerPanel; Slider _slider; Button _confirm; float _held; TextMeshProUGUI _hint; CanvasGroup _group;

        void Start()
        {
            _ctrl = FindAnyObjectByType<TowerRepairController>();
            var ui = FindAnyObjectByType<Gamora.UI.TowerSiteUI>();
            if (ui != null)
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                _slider = typeof(Gamora.UI.TowerSiteUI).GetField("frequencySlider", F)?.GetValue(ui) as Slider;
                _confirm = typeof(Gamora.UI.TowerSiteUI).GetField("confirmButton", F)?.GetValue(ui) as Button;
                _tunerPanel = typeof(Gamora.UI.TowerSiteUI).GetField("tunerPanel", F)?.GetValue(ui) as GameObject;
            }
            var canvas = MadushaUI.MakeCanvas(transform, "TunerHint", 545);
            _group = canvas.gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f; _group.blocksRaycasts = false;
            MadushaUI.Band(canvas.transform, new Vector2(0.2f, 0.06f), new Vector2(0.8f, 0.13f), new Color(0f, 0f, 0f, 0.65f));
            _hint = MadushaUI.Text(canvas.transform, new Vector2(0.2f, 0.065f), new Vector2(0.8f, 0.125f), 22, MadushaUI.Cream);
        }

        /// <summary>Set by TowerStory: our repair screens (cable splice, breaker box) take the [E] first. Returns true when handled.</summary>
        public static System.Func<TowerStepInteractable, GameObject, bool> Override;
        public static System.Func<string> PromptOverride;

        static readonly FieldInfo CurrentField = typeof(Gamora.Player.Interactor).GetField("_current", BindingFlags.Instance | BindingFlags.NonPublic);
        Gamora.Player.Interactor _interactor; Gamora.Player.FirstPersonController _fpc;

        /// <summary>Backup for the repair devices: if you stand next to the generator / breaker box / console and look at it,
        /// [E] works even when the normal look-at check misses it (something thin in the way, or standing too close).</summary>
        bool UseAssist()
        {
            if (_fpc == null) _fpc = FindAnyObjectByType<Gamora.Player.FirstPersonController>();
            if (_interactor == null) _interactor = FindAnyObjectByType<Gamora.Player.Interactor>();
            var cam = Camera.main;
            if (_fpc == null || !_fpc.enabled || cam == null || Time.timeScale <= 0f || _ctrl == null) return false;
            if (_ctrl.CurrentStep == TowerRepairStep.Completed) return false;
            var need = _ctrl.CurrentStep <= TowerRepairStep.ConnectPowerCable ? TowerDeviceType.Generator
                     : _ctrl.CurrentStep == TowerRepairStep.FixShortCircuit ? TowerDeviceType.BreakerBox : TowerDeviceType.RadioConsole;
            // the device this step needs, if you are next to it and roughly looking at it
            TowerStepInteractable dev = null;
            foreach (var d in FindObjectsByType<TowerStepInteractable>()) if (DeviceType(d) == need) { dev = d; break; }
            if (dev == null) return false;
            var col = dev.GetComponent<Collider>(); var p = col != null ? col.bounds.center : dev.transform.position;
            var to = p - cam.transform.position;
            if (to.magnitude > 3.8f || Vector3.Angle(cam.transform.forward, to) > 50f) return false;
            var current = _interactor != null && CurrentField != null ? CurrentField.GetValue(_interactor) as Object : null;
            _hint.text = MadushaUI.Keys("[E] " + (PromptOverride?.Invoke() ?? dev.PromptText));
            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame && !(MadushaScreenFX.Exists && MadushaScreenFX.I.NoteBlocksInteract))
            {
                var inv = FindAnyObjectByType<Gamora.Inventory.Inventory>();
                Debug.Log($"[Madusha] Tower [E]: step={_ctrl.CurrentStep}, near={dev.name}, team look-at={(current != null ? ((Component)current).name : "nothing")}, " +
                          $"fuel={(inv != null ? inv.GetCount("fuel") : -1)}/{Gamora.Core.QuestState.HasFuel}, cable={(inv != null ? inv.GetCount("power_cable") : -1)}/{Gamora.Core.QuestState.HasPowerCable}, fuse={(inv != null ? inv.GetCount("fuse") : -1)}/{Gamora.Core.QuestState.HasFuse}");
                StartCoroutine(UseNextFrame(dev, _ctrl.CurrentStep));
            }
            return true;
        }

        // one frame later, so the team's own [E] (on whatever else it was pointing at) can't overwrite the result
        System.Collections.IEnumerator UseNextFrame(TowerStepInteractable dev, TowerRepairStep before)
        {
            yield return null;
            if (_ctrl.CurrentStep != before) yield break;                            // the team's own [E] already did it
            if (Override != null && Override(dev, _interactor != null ? _interactor.gameObject : _fpc.gameObject)) yield break;   // our repair screen handles it
            dev.Interact(_interactor != null ? _interactor.gameObject : _fpc.gameObject);
            Debug.Log($"[Madusha] Tower [E] backup used on {dev.name}: step is now {_ctrl.CurrentStep}");
        }

        static readonly FieldInfo DeviceField = typeof(TowerStepInteractable).GetField("deviceType", BindingFlags.Instance | BindingFlags.NonPublic);
        static TowerDeviceType DeviceType(TowerStepInteractable t) => DeviceField != null ? (TowerDeviceType)DeviceField.GetValue(t) : TowerDeviceType.Generator;

        void Update()
        {
            // demo safety: [F9] gives the tower repair items (for testing the tower scene on its own, or if something went wrong)
            var k9 = Keyboard.current;
            if (k9 != null && k9.f9Key.wasPressedThisFrame)
            {
                var inv = FindAnyObjectByType<Gamora.Inventory.Inventory>();
                if (inv != null)
                {
                    foreach (var id in new[] { "fuel", "power_cable", "fuse", "military_radio" }) if (!inv.Has(id)) inv.Add(id, 1);
                    Gamora.Core.QuestState.SyncFromInventory(inv);
                    var st = FindAnyObjectByType<Gamora.Player.PlayerStats>();
                    if (st != null && !st.IsDead) { st.Heal(st.MaxHealth); st.RestoreHunger(st.MaxHunger); st.RestoreStamina(st.MaxStamina); }
                    MadushaScreenFX.I.Message("Tower items added (fuel, power cable, fuse, radio) and health / food refilled.", 2.5f);
                }
            }
            // if the player dies with the tuner open, close it so the two screens don't sit on top of each other
            var stats = FindAnyObjectByType<Gamora.Player.PlayerStats>();
            if (stats != null && stats.IsDead && _tunerPanel != null && _tunerPanel.activeSelf) _tunerPanel.SetActive(false);   // (only hides it - the death screen keeps the mouse)
            bool open = _ctrl != null && _ctrl.IsTuningOpen && _slider != null && _slider.isActiveAndEnabled;
            if (!open) { _held = 0f; _group.alpha = Mathf.MoveTowards(_group.alpha, UseAssist() ? 1f : 0f, Time.unscaledDeltaTime * 6f); return; }
            _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime * 5f);
            float target = _ctrl.TargetFrequency, v = _slider.value;
            var kb = Keyboard.current;
            int dir = 0;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir += 1;
            }
            if (dir != 0)
            {
                _held += Time.unscaledDeltaTime;
                float speed = _held < 0.35f ? 2f : Mathf.Lerp(4f, 14f, Mathf.Clamp01((_held - 0.35f) / 1.5f));   // MHz per second
                if (kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) v += dir * 0.1f;
                else v += dir * speed * Time.unscaledDeltaTime;
            }
            else
            {
                _held = 0f;
                if (Mathf.Abs(v - target) < 2f) v = Mathf.MoveTowards(v, target, Time.unscaledDeltaTime * 1.2f);   // the signal pulls you in
            }
            v = Mathf.Clamp(v, _slider.minValue, _slider.maxValue);
            if (!Mathf.Approximately(v, _slider.value)) _slider.value = v;                // fires the team's own OnFrequencyChanged
            bool locked = Mathf.Abs(_slider.value - target) <= 0.65f;
            _hint.text = MadushaUI.Keys(locked ? "Signal locked!   [Enter] confirm" : $"[A] [D] tune   -   target {target:0.0} MHz   -   get close and the signal pulls you in");
            if (locked && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && _confirm != null && _confirm.interactable)
                _confirm.onClick.Invoke();
        }
    }
}
