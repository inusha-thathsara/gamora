using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    public static class JungleTidy
    {
        private const string TreeGroupName = "Trees";
        private const string PlantGroupName = "Plants";
        private const string RockGroupName = "Rocks";
        private const float TreePathClearance = 4.5f;
        private const float PlantPathClearance = 2f;
        private const float RockPathClearance = 4f;
        private const float TreeSink = 0.15f;
        private const float PlantSink = 0.05f;
        private const float RockSinkPerScale = 0.25f;
        private const float RockMaxTilt = 12f;
        private const float PlantMaxTilt = 4f;

        private static readonly string[] PackFolders =
        {
            "Assets/PolyMount",
            "Assets/JC_StylizedNature_Lite",
            "Assets/JC_StylizedRocks_Lite",
            "Assets/Silver_Cats"
        };

        private const int ArrangeAttemptsPerProp = 300;
        private const float TreeSpacing = 6f;
        private const float PalmSpacing = 4f;
        private const float PlantSpacing = 1.6f;
        private const float RockSpacing = 3f;
        private const float MaxPlantSteepness = 35f;
        private const float MaxTreeSteepness = 30f;
        private const float MinArrangeDepth = 0.06f;
        private const float MaxArrangeDepth = 0.92f;

        private static readonly string[] PathsideKeywords = { "palm", "banana" };
        private static readonly string[] TreeKeywords = { "tree", "palm", "fir", "pine", "cedar", "larch" };
        private static readonly string[] RockKeywords = { "rock", "stone" };
        private static readonly string[] SkippedKeywords = { "cloud", "terrain", "camera" };

        private enum PropKind
        {
            Tree,
            Plant,
            Rock
        }

        [MenuItem("Gamora/Madusha/Tidy Jungle Props")]
        public static void Tidy()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
            {
                EditorUtility.DisplayDialog("Tidy Jungle Props", "Show the jungle Terrain first.", "OK");
                return;
            }

            var props = FindPackInstances();
            if (props.Count == 0)
            {
                EditorUtility.DisplayDialog("Tidy Jungle Props", "No trees, plants or rocks from the nature packs found in the scene.", "OK");
                return;
            }

            var groups = new Dictionary<PropKind, Transform>
            {
                { PropKind.Tree, GetOrCreateGroup(TreeGroupName) },
                { PropKind.Plant, GetOrCreateGroup(PlantGroupName) },
                { PropKind.Rock, GetOrCreateGroup(RockGroupName) }
            };

            foreach (var prop in props)
            {
                var kind = Classify(prop.Value);
                TidyProp(prop.Key, kind, groups[kind], terrain);
            }

            EditorUtility.DisplayDialog("Tidy Jungle Props", "Tidied " + props.Count + " object(s).", "OK");
        }

        [MenuItem("Gamora/Madusha/Arrange Jungle Props")]
        public static void Arrange()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
            {
                EditorUtility.DisplayDialog("Arrange Jungle Props", "Show the jungle Terrain first.", "OK");
                return;
            }

            var props = FindPackInstances();
            if (props.Count == 0)
            {
                EditorUtility.DisplayDialog("Arrange Jungle Props", "No trees, plants or rocks from the nature packs found in the scene.", "OK");
                return;
            }

            var groups = new Dictionary<PropKind, Transform>
            {
                { PropKind.Tree, GetOrCreateGroup(TreeGroupName) },
                { PropKind.Plant, GetOrCreateGroup(PlantGroupName) },
                { PropKind.Rock, GetOrCreateGroup(RockGroupName) }
            };

            var placedPositions = new List<Vector3>();
            var ordered = new List<KeyValuePair<GameObject, string>>(props);
            ordered.Sort((first, second) => ArrangeOrder(first.Value).CompareTo(ArrangeOrder(second.Value)));

            foreach (var prop in ordered)
            {
                var kind = Classify(prop.Value);
                if (kind != PropKind.Rock)
                {
                    Undo.RecordObject(prop.Key.transform, "Arrange Jungle Props");
                    prop.Key.transform.position = FindArrangedPosition(prop.Value, kind, terrain, placedPositions);
                    prop.Key.transform.rotation = Quaternion.identity;
                }
                TidyProp(prop.Key, kind, groups[kind], terrain);
                placedPositions.Add(prop.Key.transform.position);
            }

            EditorUtility.DisplayDialog("Arrange Jungle Props", "Arranged " + props.Count + " object(s).", "OK");
        }

        private static int ArrangeOrder(string sourceName)
        {
            switch (Classify(sourceName))
            {
                case PropKind.Rock:
                    return 0;
                case PropKind.Tree:
                    return IsPathside(sourceName) ? 2 : 1;
                default:
                    return IsPathside(sourceName) ? 2 : 3;
            }
        }

        private static bool IsPathside(string sourceName)
        {
            var lowerName = sourceName.ToLowerInvariant();
            foreach (var keyword in PathsideKeywords)
            {
                if (lowerName.Contains(keyword))
                {
                    return true;
                }
            }
            return false;
        }

        private static Vector3 FindArrangedPosition(string sourceName, PropKind kind, Terrain terrain, List<Vector3> placedPositions)
        {
            var terrainData = terrain.terrainData;
            var size = terrainData.size;
            var origin = terrain.transform.position;
            var pathside = IsPathside(sourceName);
            var spacing = pathside ? PalmSpacing : kind == PropKind.Tree ? TreeSpacing : PlantSpacing;
            var maxSteepness = kind == PropKind.Tree ? MaxTreeSteepness : MaxPlantSteepness;
            var clearance = PathClearance(kind);
            var fallback = Vector3.zero;
            var hasFallback = false;

            for (var attempt = 0; attempt < ArrangeAttemptsPerProp; attempt++)
            {
                var depth = Random.Range(MinArrangeDepth, MaxArrangeDepth);
                var side = Random.value < 0.5f ? -1f : 1f;
                float distanceFromPath;
                if (pathside)
                {
                    distanceFromPath = Random.Range(clearance, 11f);
                }
                else if (kind == PropKind.Tree)
                {
                    distanceFromPath = Random.Range(7f, 45f);
                }
                else
                {
                    distanceFromPath = Random.value < 0.5f ? Random.Range(clearance, 9f) : Random.Range(9f, 40f);
                }

                var across = JungleTerrainGenerator.PathCenter(depth) + side * distanceFromPath / size.x;
                if (across < 0.03f || across > 0.97f)
                {
                    continue;
                }
                if (terrainData.GetSteepness(across, depth) > maxSteepness)
                {
                    continue;
                }

                var candidate = new Vector3(origin.x + across * size.x, 0f, origin.z + depth * size.z);
                if (!hasFallback)
                {
                    fallback = candidate;
                    hasFallback = true;
                }
                if (IsFarEnough(candidate, placedPositions, spacing))
                {
                    return candidate;
                }
            }

            return hasFallback ? fallback : new Vector3(origin.x + size.x * 0.3f, 0f, origin.z + size.z * 0.5f);
        }

        private static bool IsFarEnough(Vector3 candidate, List<Vector3> placedPositions, float spacing)
        {
            var spacingSquared = spacing * spacing;
            foreach (var placed in placedPositions)
            {
                var offsetX = placed.x - candidate.x;
                var offsetZ = placed.z - candidate.z;
                if (offsetX * offsetX + offsetZ * offsetZ < spacingSquared)
                {
                    return false;
                }
            }
            return true;
        }

        private static void TidyProp(GameObject prop, PropKind kind, Transform group, Terrain terrain)
        {
            if (prop.transform.parent != group)
            {
                Undo.SetTransformParent(prop.transform, group, "Tidy Jungle Props");
            }
            Undo.RecordObject(prop.transform, "Tidy Jungle Props");

            var size = terrain.terrainData.size;
            var origin = terrain.transform.position;
            var position = prop.transform.position;
            var across = Mathf.Clamp01((position.x - origin.x) / size.x);
            var depth = Mathf.Clamp01((position.z - origin.z) / size.z);
            var pathCenter = JungleTerrainGenerator.PathCenter(depth);
            var offsetFromPath = (across - pathCenter) * size.x;
            var clearance = PathClearance(kind);
            if (Mathf.Abs(offsetFromPath) < clearance && depth < 0.97f)
            {
                var side = offsetFromPath >= 0f ? 1f : -1f;
                position.x = origin.x + (pathCenter + side * clearance / size.x) * size.x;
            }

            position.y = terrain.SampleHeight(position) + origin.y - Sink(kind, prop.transform.localScale.y);
            prop.transform.position = position;

            var euler = prop.transform.eulerAngles;
            var isUnrotated = Mathf.Approximately(euler.x, 0f) && Mathf.Approximately(euler.y, 0f) && Mathf.Approximately(euler.z, 0f);
            if (isUnrotated)
            {
                var tilt = kind == PropKind.Rock ? RockMaxTilt : kind == PropKind.Plant ? PlantMaxTilt : 0f;
                prop.transform.rotation = Quaternion.Euler(Random.Range(-tilt, tilt), Random.Range(0f, 360f), Random.Range(-tilt, tilt));
            }

            prop.isStatic = true;
        }

        private static float PathClearance(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Tree:
                    return TreePathClearance;
                case PropKind.Rock:
                    return RockPathClearance;
                default:
                    return PlantPathClearance;
            }
        }

        private static float Sink(PropKind kind, float scale)
        {
            switch (kind)
            {
                case PropKind.Tree:
                    return TreeSink;
                case PropKind.Rock:
                    return RockSinkPerScale * scale;
                default:
                    return PlantSink;
            }
        }

        private static PropKind Classify(string sourceName)
        {
            var lowerName = sourceName.ToLowerInvariant();
            foreach (var keyword in RockKeywords)
            {
                if (lowerName.Contains(keyword))
                {
                    return PropKind.Rock;
                }
            }
            if (lowerName.Contains("stump") || lowerName.Contains("branch"))
            {
                return PropKind.Plant;
            }
            foreach (var keyword in TreeKeywords)
            {
                if (lowerName.Contains(keyword))
                {
                    return PropKind.Tree;
                }
            }
            return PropKind.Plant;
        }

        private static Dictionary<GameObject, string> FindPackInstances()
        {
            var instances = new Dictionary<GameObject, string>();
            foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var candidate = transform.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(candidate))
                {
                    continue;
                }
                var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(candidate);
                var sourcePath = source != null ? AssetDatabase.GetAssetPath(source) : string.Empty;
                if (IsInPackFolder(sourcePath) && !IsSkipped(source.name))
                {
                    instances[candidate] = source.name;
                }
            }
            return instances;
        }

        private static bool IsSkipped(string sourceName)
        {
            var lowerName = sourceName.ToLowerInvariant();
            foreach (var keyword in SkippedKeywords)
            {
                if (lowerName.Contains(keyword))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsInPackFolder(string assetPath)
        {
            foreach (var folder in PackFolders)
            {
                if (assetPath.StartsWith(folder))
                {
                    return true;
                }
            }
            return false;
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
            Undo.RegisterCreatedObjectUndo(group, "Tidy Jungle Props");
            return group.transform;
        }
    }
}
