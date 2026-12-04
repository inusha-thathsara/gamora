using System;
using UnityEngine;
using Gamora.Core;

namespace Gamora.World
{
    public enum QuestFlagType { None, Torch, Radio, Fuse, Fuel, PowerCable }

    /// <summary>
    /// World pickup interactable (Fuel Can, Official Power Cable, Med Pack, etc.).
    /// </summary>
    public class PickupItem : MonoBehaviour, IInteractable
    {
        [SerializeField] string itemId;
        [SerializeField] string displayName;
        [SerializeField] int count = 1;
        [SerializeField] QuestFlagType questFlag = QuestFlagType.None;
        [SerializeField] ParticleSystem pickupBurst;

        public static event Action<string, int> OnAnyItemPickedUp;

        bool _collected;

        public bool IsCollected => _collected;
        public string PromptText => _collected ? string.Empty : $"Pick up {displayName}";

        public void Interact(GameObject interactor)
        {
            if (_collected) return;
            _collected = true;

            var inv = interactor != null ? interactor.GetComponent<Inventory.Inventory>() : null;
            if (inv != null) inv.Add(itemId, count);

            switch (questFlag)
            {
                case QuestFlagType.Torch:      QuestState.HasTorch = true; break;
                case QuestFlagType.Radio:      QuestState.HasRadio = true; break;
                case QuestFlagType.Fuse:       QuestState.HasFuse = true; break;
                case QuestFlagType.Fuel:       QuestState.HasFuel = true; break;
                case QuestFlagType.PowerCable: QuestState.HasPowerCable = true; break;
            }
            QuestState.NotifyChanged();
            OnAnyItemPickedUp?.Invoke(itemId, count);

            BeachAudioSynth.Instance?.PlayPickup();
            CampAudioSynth.Instance?.PlayPickup();

            if (pickupBurst != null)
            {
                pickupBurst.transform.SetParent(null, true);
                pickupBurst.Play();
            }

            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var l in GetComponentsInChildren<Light>(true)) l.enabled = false;
        }
    }
}
