using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    public static class JungleVegetationScatter
    {
        private const int UndergrowthPerClick = 140;
        private const int TreesPerClick = 25;
        private const int CreepyPerClick = 14;
        private const int AttemptsPerProp = 60;
        private const float MinDepth = 0.05f;
        private const float MaxTreeDepth = 0.8f;
        private const float MaxUndergrowthDepth = 0.84f;
        private const float UndergrowthPathClearance = 1.5f;
        private const float TreePathClearance = 5f;
        private const float CreepyPathClearance = 3.5f;
        private const float MaxReach = 60f;
        private const float TreeSpacing = 4.5f;
        private const float MaxUndergrowthSteepness = 38f;
        private const float MaxTreeSteepness = 30f;

        private static readonly string[] PackFolders =
        {
            "Assets/PolyMount",
            "Assets/JC_StylizedNature_Lite",
            "Assets/Silver_Cats"
        };

        private static readonly string[] UndergrowthKeywords = { "grass", "shrub", "fern", "plant", "plantain", "dandelion", "banana", "vine", "boletus" };
        private static readonly string[] TreeKeywords = { "treetype", "palm", "sm_tree" };
        private static readonly string[] CreepyKeywords = { "deadtree", "stump", "branch", "mushroom" };
        private static readonly string[] ExcludedKeywords = { "cloud", "terrain", "apple", "carrot", "corn", "cactus", "camera", "fir", "pine", "larch", "cedar" };

        private enum Category
        {
            Undergrowth,
            Tree,
            Creepy
        }

        [MenuItem("Gamora/Madusha/Add Jungle Vegetation")]
        public static void AddVegetation()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
            {
                EditorUtility.DisplayDialog("Add Jungle Vegetation", "Show the jungle Terrain first.", "OK");
                return;
            }

            var undergrowth = LoadPrefabs(UndergrowthKeywords);
            var trees = LoadPrefabs(TreeKeywords);
            var creepy = LoadPrefabs(CreepyKeywords);
            if (undergrowth.Count + trees.Count + creepy.Count == 0)
            {
                EditorUtility.DisplayDialog("Add Jungle Vegetation", "No vegetation prefabs found in the nature packs.", "OK");
                return;
            }

            var treeGroup = GetOrCreateGroup("Trees");
            var plantGroup = GetOrCreateGroup("Plants");
            var treePositions = CollectChildPositions(treeGroup);

            var placed = 0;
            placed += PlaceBatch(terrain, trees, Category.Tree, TreesPerClick, treeGroup, treePositions);
            placed += PlaceBatch(terrain, creepy, Category.Creepy, CreepyPerClick, treeGroup, treePositions);
            placed += PlaceBatch(terrain, undergrowth, Category.Undergrowth, UndergrowthPerClick, plantGroup, treePositions);

            EditorUtility.DisplayDialog("Add Jungle Vegetation", "Added " + placed + " object(s).", "OK");
        }

        private static int PlaceBatch(Terrain terrain, List<GameObject> prefabs, Category category, int count, Transform group, List<Vector3> treePositions)
        {
            if (prefabs.Count == 0)
            {
                return 0;
            }
            var placed = 0;
            for (var index = 0; index < count; index++)
            {
                if (!TryFindSpot(terrain, category, treePositions, out var position))
                {
                    continue;
                }
                var prefab = prefabs[Random.Range(0, prefabs.Count)];
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                Undo.RegisterCreatedObjectUndo(instance, "Add Jungle Vegetation");
                var tilt = category == Category.Undergrowth ? 5f : category == Category.Creepy ? 8f : 0f;
                instance.transform.SetPositionAndRotation(position, Quaternion.Euler(Random.Range(-tilt, tilt), Random.Range(0f, 360f), Random.Range(-tilt, tilt)));
                instance.transform.localScale *= ScaleFor(category);
                instance.isStatic = true;
                if (category != Category.Undergrowth)
                {
                    treePositions.Add(position);
                }
                placed++;
            }
            return placed;
        }

        private static bool TryFindSpot(Terrain terrain, Category category, List<Vector3> treePositions, out Vector3 position)
        {
            var terrainData = terrain.terrainData;
            var size = terrainData.size;
            var origin = terrain.transform.position;
            var clearance = category == Category.Tree ? TreePathClearance : category == Category.Creepy ? CreepyPathClearance : UndergrowthPathClearance;
            var maxDepth = category == Category.Undergrowth ? MaxUndergrowthDepth : MaxTreeDepth;
            var maxSteepness = category == Category.Undergrowth ? MaxUndergrowthSteepness : MaxTreeSteepness;

            for (var attempt = 0; attempt < AttemptsPerProp; attempt++)
            {
                var depth = Random.Range(MinDepth, maxDepth);
                var side = Random.value < 0.5f ? -1f : 1f;
                var nearPath = category == Category.Undergrowth && Random.value < 0.45f;
                var distance = nearPath ? Random.Range(clearance, 7f) : Random.Range(clearance, MaxReach);
                var across = JungleTerrainGenerator.PathCenter(depth) + side * distance / size.x;
                if (across < 0.02f || across > 0.98f)
                {
                    continue;
                }
                if (terrainData.GetSteepness(across, depth) > maxSteepness)
                {
                    continue;
                }
                var candidate = new Vector3(origin.x + across * size.x, 0f, origin.z + depth * size.z);
                if (category != Category.Undergrowth && !IsFarEnough(candidate, treePositions))
                {
                    continue;
                }
                var sink = category == Category.Undergrowth ? 0.05f : 0.15f;
                candidate.y = terrain.SampleHeight(candidate) + origin.y - sink;
                position = candidate;
                return true;
            }
            position = Vector3.zero;
            return false;
        }

        private static bool IsFarEnough(Vector3 candidate, List<Vector3> treePositions)
        {
            foreach (var existing in treePositions)
            {
                var offsetX = existing.x - candidate.x;
                var offsetZ = existing.z - candidate.z;
                if (offsetX * offsetX + offsetZ * offsetZ < TreeSpacing * TreeSpacing)
                {
                    return false;
                }
            }
            return true;
        }

        private static float ScaleFor(Category category)
        {
            switch (category)
            {
                case Category.Tree:
                    return Random.Range(0.85f, 1.5f);
                case Category.Creepy:
                    return Random.Range(1f, 1.8f);
                default:
                    return Random.Range(0.7f, 1.5f);
            }
        }

        private static List<GameObject> LoadPrefabs(string[] keywords)
        {
            var prefabs = new List<GameObject>();
            var existingFolders = System.Array.FindAll(PackFolders, AssetDatabase.IsValidFolder);
            if (existingFolders.Length == 0)
            {
                return prefabs;
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", existingFolders))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var lowerName = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (ContainsAny(lowerName, ExcludedKeywords) || !ContainsAny(lowerName, keywords))
                {
                    continue;
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                {
                    prefabs.Add(prefab);
                }
            }
            return prefabs;
        }

        private static bool ContainsAny(string text, string[] keywords)
        {
            foreach (var keyword in keywords)
            {
                if (text.Contains(keyword))
                {
                    return true;
                }
            }
            return false;
        }

        private static List<Vector3> CollectChildPositions(Transform group)
        {
            var positions = new List<Vector3>();
            foreach (Transform child in group)
            {
                positions.Add(child.position);
            }
            return positions;
        }

        private static Transform GetOrCreateGroup(string groupName)
        {
            var existing = GameObject.Find(groupName);
            if (existing != null)
            {
                return existing.transform;
            }
            var group = new GameObject(groupName);
            group.isStatic = true;
            Undo.RegisterCreatedObjectUndo(group, "Add Jungle Vegetation");
            return group.transform;
        }
    }
}
