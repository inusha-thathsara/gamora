using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Core
{
    /// <summary>
    /// Persistent progression state across Beach -> Jungle -> Cave -> Army Camp -> Tower -> Extraction.
    /// </summary>
    public static class QuestState
    {
        public static bool HasTorch;
        public static bool HasRadio;
        public static bool HasFuse;
        public static bool HasFuel;
        public static bool HasPowerCable;
        public static bool TowerActivated;
        public static bool Escaped;

        public static bool HasSavedInventory;
        public static readonly Dictionary<string, int> SavedInventoryCounts = new();

        public static bool HasSavedStats;
        public static float SavedHealth = 100f;
        public static float SavedStamina = 100f;
        public static float SavedHunger = 100f;

        public static event Action OnQuestStateChanged;

        public static void SavePlayerState(Inventory.Inventory inv, Player.PlayerStats stats)
        {
            if (inv != null)
            {
                SavedInventoryCounts.Clear();
                foreach (var kv in inv.Items)
                {
                    if (kv.Value > 0)
                        SavedInventoryCounts[kv.Key] = kv.Value;
                }
                HasSavedInventory = true;
                SyncFromInventory(inv);
            }

            if (stats != null && !stats.IsDead)
            {
                SavedHealth = stats.Health;
                SavedStamina = stats.Stamina;
                SavedHunger = stats.Hunger;
                HasSavedStats = true;
            }
        }

        public static void SyncFromInventory(Inventory.Inventory inv)
        {
            if (inv == null) return;
            HasTorch      |= inv.Has("torch");
            HasRadio      |= inv.Has("military_radio");
            HasFuse       |= inv.Has("fuse");
            HasFuel       |= inv.Has("fuel");
            HasPowerCable |= inv.Has("power_cable");
            OnQuestStateChanged?.Invoke();
        }

        public static void NotifyChanged() => OnQuestStateChanged?.Invoke();

        public static void ResetAll()
        {
            HasTorch = HasRadio = HasFuse = HasFuel = HasPowerCable = TowerActivated = Escaped = false;
            HasSavedInventory = HasSavedStats = false;
            SavedInventoryCounts.Clear();
            OnQuestStateChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlayStart()
        {
            HasTorch = HasRadio = HasFuse = HasFuel = HasPowerCable = TowerActivated = Escaped = false;
            HasSavedInventory = HasSavedStats = false;
            SavedInventoryCounts.Clear();
            OnQuestStateChanged = null;
        }
    }
}
