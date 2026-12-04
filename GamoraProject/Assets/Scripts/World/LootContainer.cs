using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Gamora.Core;

namespace Gamora.World
{
    [Serializable]
    public struct LootEntry
    {
        public string itemId;
        public int minCount;
        public int maxCount;
    }

    /// <summary>
    /// Lootable wooden crate with pooled loot-burst particles, audio feedback, and first-open event.
    /// </summary>
    public class LootContainer : MonoBehaviour, IInteractable
    {
        [SerializeField] string containerName = "Wooden Crate";
        [SerializeField] List<LootEntry> loot = new();
        [SerializeField] ParticleSystem lootBurstParticles;
        [SerializeField] UnityEvent onFirstOpened;

        public static event Action<string, int> OnAnyItemLooted;

        bool _opened;

        public bool IsOpened => _opened;
        public string PromptText => _opened ? $"{containerName} (Empty)" : $"Loot {containerName}";

        public void Interact(GameObject interactor)
        {
            if (_opened) return;
            _opened = true;

            BeachAudioSynth.Instance?.PlayCrateOpen();

            if (lootBurstParticles != null)
            {
                lootBurstParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                lootBurstParticles.Play();
            }

            var inv = interactor != null ? interactor.GetComponent<Inventory.Inventory>() : null;
            if (inv != null)
            {
                foreach (var entry in loot)
                {
                    int amount = UnityEngine.Random.Range(entry.minCount, entry.maxCount + 1);
                    if (amount > 0)
                    {
                        inv.Add(entry.itemId, amount);
                        OnAnyItemLooted?.Invoke(entry.itemId, amount);
                    }
                }
                BeachAudioSynth.Instance?.PlayPickup();
            }

            onFirstOpened?.Invoke();
        }
    }
}
