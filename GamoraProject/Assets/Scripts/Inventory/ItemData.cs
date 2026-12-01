using UnityEngine;

namespace Gamora.Inventory
{
    public enum ItemCategory { Consumable, Tool, Quest, Material }

    [CreateAssetMenu(menuName = "Gamora/Item Data", fileName = "NewItem")]
    public class ItemData : ScriptableObject
    {
        public string id;
        public string displayName;
        public ItemCategory category;
        public Sprite icon;
        public int maxStack = 10;

        [Header("Consumable Effects")]
        public float healthRestore;
        public float staminaRestore;
        public float hungerRestore;
    }
}
