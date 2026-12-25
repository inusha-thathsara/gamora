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
        public bool IsEquipmentCrate => gameObject.scene.name == "Beach" &&
            loot.Exists(item => item.itemId == "torch") && loot.Exists(item => item.itemId == "military_radio");

        public bool IsLockedSupply { get; private set; }
        public bool RequiresPick => IsEquipmentCrate || IsLockedSupply;

        // Beach crates have unique authored names. Keep the selection independent
        // of Unity instance IDs and discovery order when reloading a checkpoint.
        internal static string SelectBeachSupply(string savedName)
        {
            var candidates = new List<LootContainer>();
            foreach (var crate in FindObjectsByType<LootContainer>())
            {
                if (crate.gameObject.scene.name != "Beach" || crate.IsEquipmentCrate) continue;
                crate.IsLockedSupply = false;
                candidates.Add(crate);
            }
            if (candidates.Count == 0) return "";
            var chosen = candidates.Find(c => c.name == savedName);
            if (!chosen) chosen = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            chosen.IsLockedSupply = true;
            return chosen.name;
        }

        public string PromptText => _opened ? $"{containerName} (Empty)" :
            IsEquipmentCrate ? "Pick lock on equipment crate" :
            IsLockedSupply ? "Pick lock on supply crate" : $"Loot {containerName}";

        internal void RestoreOpened()
        {
            if (RequiresPick) _opened = true;
        }

        public void Interact(GameObject interactor)
        {
            if (_opened || CrateLock.CapturesInput) return;
            if (RequiresPick)
            {
                if (!TryGetComponent<CrateLock>(out var puzzle)) puzzle = gameObject.AddComponent<CrateLock>();
                puzzle.Begin(this, interactor);
                return;
            }
            Open(interactor);
        }

        internal void Unlock(GameObject interactor)
        {
            if (_opened || !interactor || !RequiresPick) return;
            Open(interactor);
            FindAnyObjectByType<Madusha.ResumeState>()?.Save();
        }

        void Open(GameObject interactor)
        {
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
