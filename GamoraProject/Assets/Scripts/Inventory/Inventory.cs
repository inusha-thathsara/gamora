using System;
using System.Collections.Generic;
using UnityEngine;
using Gamora.Crafting;
using Gamora.Player;

namespace Gamora.Inventory
{
    /// <summary>
    /// Stores player items by id and integrates with RecipeDatabase and PlayerStats.
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        [SerializeField] List<ItemData> knownItems = new();
        [SerializeField] List<string> startingItems = new();

        readonly Dictionary<string, int> _counts = new();
        readonly Dictionary<string, ItemData> _catalog = new();

        public IReadOnlyDictionary<string, int> Items => _counts;
        public IReadOnlyDictionary<string, ItemData> Catalog => _catalog;
        public event Action OnInventoryChanged;

        public ItemData GetItemData(string itemId) =>
            !string.IsNullOrEmpty(itemId) && _catalog.TryGetValue(itemId, out var d) ? d : null;

        void Awake()
        {
            foreach (var item in Resources.LoadAll<ItemData>("Items"))
            {
                if (item != null && !string.IsNullOrEmpty(item.id))
                    _catalog[item.id] = item;
            }
            foreach (var item in knownItems)
            {
                if (item != null && !string.IsNullOrEmpty(item.id))
                    _catalog[item.id] = item;
            }
            if (Core.QuestState.HasSavedInventory)
            {
                foreach (var kv in Core.QuestState.SavedInventoryCounts)
                {
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0)
                        _counts[kv.Key] = kv.Value;
                }
            }
            else
            {
                foreach (var id in startingItems)
                {
                    if (!string.IsNullOrEmpty(id))
                        _counts[id] = GetCount(id) + 1;
                }
            }
        }

        public int GetCount(string itemId) => _counts.TryGetValue(itemId, out var c) ? c : 0;

        public bool Has(string itemId, int count = 1) => GetCount(itemId) >= count;

        public void Add(string itemId, int count = 1)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return;
            _counts[itemId] = GetCount(itemId) + count;
            OnInventoryChanged?.Invoke();
        }

        public bool Remove(string itemId, int count = 1)
        {
            if (count <= 0 || !Has(itemId, count)) return false;
            int remaining = GetCount(itemId) - count;
            if (remaining <= 0) _counts.Remove(itemId);
            else _counts[itemId] = remaining;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool UseConsumable(string itemId, PlayerStats stats)
        {
            if (stats == null || stats.IsDead || !Has(itemId)) return false;
            if (!_catalog.TryGetValue(itemId, out var data) || data.category != ItemCategory.Consumable)
                return false;

            stats.Heal(data.healthRestore);
            stats.RestoreStamina(data.staminaRestore);
            stats.RestoreHunger(data.hungerRestore);
            string sfx = itemId switch
            {
                "bandage" or "med_pack" => "Interactions/sfx_bandage_wrap",
                "energy_drink" => "Interactions/sfx_drink_gulp",
                _ => "Interactions/sfx_eat_crunch"
            };
            Core.AudioLibrary.Play2D(sfx, 0.75f);
            Remove(itemId, 1);
            return true;
        }

        public bool TryCraft(string recipeId)
        {
            var recipe = RecipeDatabase.Get(recipeId);
            if (recipe == null || !RecipeDatabase.Craft(recipe, _counts)) return false;
            OnInventoryChanged?.Invoke();
            return true;
        }
    }
}
