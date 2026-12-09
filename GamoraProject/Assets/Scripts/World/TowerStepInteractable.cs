using System.Collections;
using UnityEngine.InputSystem;
using UnityEngine;

namespace Gamora.World
{
    /// <summary>
    /// Attaches to Generator, Breaker Box, and Radio Console to route [E] interaction to TowerRepairController.
    /// </summary>
    public class TowerStepInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] TowerRepairController controller;
        [SerializeField] TowerDeviceType deviceType;

        const float FillDuration = 5f;
        float _elapsed;
        bool _pouring;

        public string PromptText => _pouring
            ? $"Refueling… {Mathf.FloorToInt(100f * _elapsed / FillDuration)}%"
            : controller != null ? controller.GetPromptForDevice(deviceType) : "Inspect Equipment";

        public void Interact(GameObject interactor)
        {
            if (!controller || _pouring) return;
            if (deviceType == TowerDeviceType.Generator && controller.CurrentStep == TowerRepairStep.RefuelGenerator)
                StartCoroutine(PourFuel(interactor));
            else
                controller.InteractWithDevice(deviceType, interactor);
        }

        IEnumerator PourFuel(GameObject interactor)
        {
            _pouring = true;
            var col = GetComponent<Collider>();
            var movement = interactor.GetComponentInParent<Gamora.Player.FirstPersonController>();
            while (Keyboard.current != null && Keyboard.current.eKey.isPressed && Time.timeScale > 0f && movement && movement.enabled)
            {
                var cam = Camera.main;
                if (!cam) break;
                var offset = (col ? col.bounds.center : transform.position) - cam.transform.position;
                bool aimed = Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 3f)
                    && hit.collider.GetComponentInParent<TowerStepInteractable>() == this;
                if (!aimed && (offset.magnitude > 3.8f || Vector3.Angle(cam.transform.forward, offset) > 50f)) break;
                _elapsed += Time.deltaTime;
                if (_elapsed >= FillDuration)
                {
                    controller.InteractWithDevice(deviceType, interactor);
                    break;
                }
                yield return null;
            }
            _elapsed = 0f;
            _pouring = false;
        }
    }
}