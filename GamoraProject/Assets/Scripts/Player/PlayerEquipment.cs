using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Gamora.Core;

namespace Gamora.Player
{
    /// <summary>
    /// Toggles the sculpted Torch [F] and official Military Radio [R] viewmodels with subtle idle sway.
    /// </summary>
    public class PlayerEquipment : MonoBehaviour
    {
        [SerializeField] Inventory.Inventory inventory;
        [SerializeField] Light torchLight;
        [SerializeField] GameObject torchViewModel;
        [SerializeField] GameObject radioViewModel;

        public bool TorchOn { get; private set; }
        public bool RadioActive { get; private set; }
        public GameObject TorchViewModel => torchViewModel;
        public GameObject RadioViewModel => radioViewModel;
        public Light TorchLight => torchLight;
        public event Action<string> OnRadioMessage;

        Vector3 _torchBasePos;
        Vector3 _radioBasePos;

        void Awake()
        {
            if (torchViewModel != null)
            {
                torchViewModel.transform.localPosition = new Vector3(0.155f, -0.22f, 0.31f);
                torchViewModel.transform.localRotation = Quaternion.Euler(14f, -14f, 12f);
                _torchBasePos = torchViewModel.transform.localPosition;
            }
            if (radioViewModel != null)
            {
                radioViewModel.transform.localPosition = new Vector3(-0.155f, -0.22f, 0.31f);
                radioViewModel.transform.localRotation = Quaternion.Euler(10f, 14f, -8f);
                _radioBasePos = radioViewModel.transform.localPosition;
            }
        }

        public void SetTorch(bool on)
        {
            if (TorchOn != on)
                AudioLibrary.Play2D("Interactions/sfx_torch_click", 0.65f, 0.96f, 1.05f);
            TorchOn = on;
            if (torchLight != null) torchLight.enabled = on;
            if (torchViewModel != null) torchViewModel.SetActive(on);
        }

        public void SetRadio(bool on)
        {
            if (RadioActive != on && BeachAudioSynth.Instance == null)
                AudioLibrary.Play2D("Interactions/sfx_radio_squelch_on", 0.65f, 0.96f, 1.04f);
            RadioActive = on;
            if (radioViewModel != null) radioViewModel.SetActive(on);
            BeachAudioSynth.Instance?.SetRadioPlaying(on);
            OnRadioMessage?.Invoke(on
                ? "MILITARY RADIO: \"...static... signal weak... reach the mountain radio tower...\""
                : string.Empty);
        }

        void Update()
        {
            if (Gamora.World.CrateLock.CapturesInput) return;
            // Subtle breathing sway on equipped viewmodels
            float swayY = Mathf.Sin(Time.time * 2.2f) * 0.008f;
            float swayX = Mathf.Cos(Time.time * 1.1f) * 0.005f;
            if (torchViewModel != null && TorchOn)
                torchViewModel.transform.localPosition = _torchBasePos + new Vector3(swayX, swayY, 0f);
            if (radioViewModel != null && RadioActive)
                radioViewModel.transform.localPosition = _radioBasePos + new Vector3(-swayX, swayY, 0f);

            var kb = Keyboard.current;
            if (kb == null || inventory == null) return;

            if (kb.fKey.wasPressedThisFrame && inventory.Has("torch"))
                SetTorch(!TorchOn);

            if (kb.rKey.wasPressedThisFrame && inventory.Has("military_radio"))
                SetRadio(!RadioActive);
        }
    }
}
