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

        public string PromptText => controller != null ? controller.GetPromptForDevice(deviceType) : "Inspect Equipment";

        public void Interact(GameObject interactor)
        {
            if (controller != null)
                controller.InteractWithDevice(deviceType, interactor);
        }
    }
}
