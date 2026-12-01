using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Gamora.Crafting
{
    [Serializable] public class IngredientData { public string item; public int count; }
    [Serializable] public class OutputData { public string item; public int count; }
    [Serializable] public class EffectData { public int health; public int hunger; public int stamina; }

    [Serializable]
    public class RecipeData
    {
        public string id;
        public string name;
        public string station;
        public List<IngredientData> ingredients;
        public OutputData output;
        public EffectData effects;
    }

    [Serializable]
    public class RecipeFile
    {
        public string version;
        public List<RecipeData> recipes;
        public string lastModified;
        public int generation;
    }

    /// <summary>
    /// Loads recipes.json from Assets/Resources/recipes.json (TextAsset named "recipes").
    /// Copy recipes.json into a Resources folder and keep the .json extension.
    /// </summary>
    public static class RecipeDatabase
    {
        static List<RecipeData> _recipes;

        public static IReadOnlyList<RecipeData> All
        {
            get { Load(); return _recipes; }
        }

        static void Load()
        {
            if (_recipes != null) return;
            var asset = Resources.Load<TextAsset>("recipes");
            if (asset == null)
            {
                Debug.LogError("recipes.json not found in a Resources folder.");
                _recipes = new List<RecipeData>();
                return;
            }
            _recipes = JsonUtility.FromJson<RecipeFile>(asset.text).recipes ?? new List<RecipeData>();
        }

        public static RecipeData Get(string id) => All.FirstOrDefault(r => r.id == id);

        public static IEnumerable<RecipeData> ForStation(string station) =>
            All.Where(r => r.station == station);

        /// <summary>inventory: item id -> count.</summary>
        public static bool CanCraft(RecipeData r, IDictionary<string, int> inventory) =>
            r.ingredients.All(i => inventory.TryGetValue(i.item, out var have) && have >= i.count);

        /// <summary>Consumes ingredients and adds output. Returns false if ingredients are missing.</summary>
        public static bool Craft(RecipeData r, IDictionary<string, int> inventory)
        {
            if (!CanCraft(r, inventory)) return false;
            foreach (var i in r.ingredients) inventory[i.item] -= i.count;
            inventory.TryGetValue(r.output.item, out var cur);
            inventory[r.output.item] = cur + r.output.count;
            return true;
        }
    }
}
