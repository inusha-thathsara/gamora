using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Gamora.Inventory;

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
    /// Lootable wooden crate. Supports guaranteed items and a first-open event (e.g. Monkey cutscene).
    /// </summary>
    public class LootContainer : MonoBehaviour, IInteractable
    {
        [SerializeField] string containerName = "Wooden Crate";
        [SerializeField] List<LootEntry> loot = new();
        [SerializeField] UnityEvent onFirstOpened;

        bool _opened;

        public string PromptText => _opened ? $"{containerName} (Empty)" : $"Open {containerName}";

        public void Interact(GameObject interactor)
        {
            if (_opened) return;
            _opened = true;

            var inv = interactor.GetComponent<Inventory.Inventory>();
            if (inv != null)
            {
                foreach (var entry in loot)
                {
                    int amount = UnityEngine.Random.Range(entry.minCount, entry.maxCount + 1);
                    if (amount > 0) inv.Add(entry.itemId, amount);
                }
            }

            onFirstOpened?.Invoke();
        }
    }
}
