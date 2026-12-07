using System.Linq;
using UnityEngine;
using Gamora.Crafting;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// [E] at the cooking pot: cooks the best "cave" recipe you have ingredients for (recipes.json).
    /// Food is eaten straight away (its health/hunger/stamina effects apply); bandages go into the inventory.
    /// Put on the CookingPotTripod (needs a collider so the [E] ray can hit it).
    /// </summary>
    public class CookingStation : MonoBehaviour, IInteractable
    {
        public string station = "cave";
        [Tooltip("Recipe ids that are kept in the inventory instead of eaten.")]
        public string[] keepInInventory = { "bandage" };

        Inventory.Inventory _lastInv;

        public string PromptText
        {
            get
            {
                var r = _lastInv != null ? BestRecipe(_lastInv) : null;
                return r != null ? $"Cook {r.name}" : "Cook (need raw food: berries, coconut, apple)";
            }
        }

        RecipeData BestRecipe(Inventory.Inventory inv)
        {
            var counts = inv.Items.ToDictionary(k => k.Key, v => v.Value);
            // biggest meal first (island_feast etc.), bandage last
            return RecipeDatabase.ForStation(station)
                .Where(r => RecipeDatabase.CanCraft(r, counts))
                .OrderBy(r => keepInInventory.Contains(r.id) ? 1 : 0)
                .ThenByDescending(r => (r.effects?.hunger ?? 0) + (r.effects?.health ?? 0))
                .FirstOrDefault();
        }

        void Update()
        {
            if (_lastInv == null) _lastInv = FindAnyObjectByType<Inventory.Inventory>();
        }

        public void Interact(GameObject interactor)
        {
            var inv = interactor.GetComponentInParent<Inventory.Inventory>();
            var stats = interactor.GetComponentInParent<PlayerStats>();
            if (inv == null) return;
            _lastInv = inv;
            var r = BestRecipe(inv);
            if (r == null)
            {
                MadushaScreenFX.I.Message("You need raw food to cook (berries, coconuts, or apples). Craft bandages in your Backpack [Tab].");
                return;
            }
            if (!inv.TryCraft(r.id)) return;
            Core.AudioLibrary.Play2D("Interactions/sfx_cooking_sizzle", 0.75f);
            if (keepInInventory.Contains(r.id))
            {
                MadushaScreenFX.I.Message($"Made: {r.name}");
                return;
            }
            inv.Remove(r.output.item, r.output.count);
            if (stats != null && r.effects != null)
            {
                stats.Heal(r.effects.health);
                stats.RestoreHunger(r.effects.hunger);
                stats.RestoreStamina(r.effects.stamina);
            }
            MadushaScreenFX.I.Message($"You cooked and ate {r.name}.");
        }
    }
}
