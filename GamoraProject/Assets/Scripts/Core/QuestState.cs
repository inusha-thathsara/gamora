using System;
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

        public static event Action OnQuestStateChanged;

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
            OnQuestStateChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlayStart()
        {
            HasTorch = HasRadio = HasFuse = HasFuel = HasPowerCable = TowerActivated = Escaped = false;
            OnQuestStateChanged = null;
        }
    }
}
