using UnityEngine;

namespace Gamora.World
{
    /// <summary>
    /// Attach to Generator, Breaker Box, and Radio Console GameObjects.
    /// Routes [E] interaction to TowerRepairController.
    /// Keeping this in its own file ensures Unity can resolve the script reference correctly.
    /// </summary>
    public class TowerStepInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] TowerRepairController controller;
        [SerializeField] TowerDeviceType deviceType;

        public TowerDeviceType DeviceType => deviceType;

        public string PromptText => controller != null
            ? controller.GetPromptForDevice(deviceType)
            : "Inspect Equipment";

        public void Interact(GameObject interactor)
        {
            if (controller != null)
                controller.InteractWithDevice(deviceType, interactor);
        }
    }
}
