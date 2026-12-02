using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    public static class JungleRockScatter
    {
        private const string RockFolder = "Assets/JC_StylizedRocks_Lite";
        private const string RockParentName = "Rocks";
        private const int PathRockCount = 14;
        private const int SlopeRockCount = 16;
        private const int ExtraPathRockCount = 10;
        private const int ExtraSlopeRockCount = 15;
        private const int MaxSlopeAttempts = 2000;
        private const float PathRockMinOffset = 4.5f;
        private const float PathRockMaxOffset = 9f;
        private const float PathRockMinScale = 0.8f;
        private const float PathRockMaxScale = 2f;
        private const float SlopeRockMinScale = 2f;
        private const float SlopeRockMaxScale = 4.5f;
        private const float SlopeMinSteepness = 14f;
        private const float SlopeMaxSteepness = 32f;
        private const float EntranceRockScale = 4f;
        private const float SinkPerScale = 0.25f;
        private const float MaxTilt = 12f;

        [MenuItem("Gamora/Madusha/Scatter Jungle Rocks")]
        public static void Scatter()
        {
            PlaceRocks(true, PathRockCount, SlopeRockCount);
        }

        [MenuItem("Gamora/Madusha/Add More Jungle Rocks")]
        public static void AddMore()
        {
            PlaceRocks(false, ExtraPathRockCount, ExtraSlopeRockCount);
        }

        private static void PlaceRocks(bool replaceExisting, int pathRockCount, int slopeRockCount)
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
            {
                EditorUtility.DisplayDialog("Scatter Jungle Rocks", "Show the jungle Terrain first.", "OK");
                return;
            }

            var rockPrefabs = LoadRockPrefabs();
            if (rockPrefabs.Count == 0)
            {
                EditorUtility.DisplayDialog("Scatter Jungle Rocks", "No rock prefabs found in " + RockFolder + ".", "OK");
                return;
            }

            var rockParent = replaceExisting ? RecreateParent() : GetOrCreateParent();
            var terrainData = terrain.terrainData;
            var size = terrainData.size;

            if (replaceExisting)
            {
                PlaceRock(rockPrefabs, rockParent, terrain, new Vector2(JungleTerrainGenerator.PathCenter(0.05f) - 9f / size.x, 0.05f), EntranceRockScale);
            }

            for (var index = 0; index < pathRockCount; index++)
            {
                var depth = Random.Range(0.06f, 0.85f);
                var side = Random.value < 0.5f ? -1f : 1f;
                var offset = Random.Range(PathRockMinOffset, PathRockMaxOffset) * side / size.x;
                var across = JungleTerrainGenerator.PathCenter(depth) + offset;
                PlaceRock(rockPrefabs, rockParent, terrain, new Vector2(across, depth), Random.Range(PathRockMinScale, PathRockMaxScale));
            }

            var placedOnSlopes = 0;
            for (var attempt = 0; attempt < MaxSlopeAttempts && placedOnSlopes < slopeRockCount; attempt++)
            {
                var across = Random.Range(0.05f, 0.95f);
                var depth = Random.Range(0.05f, 0.9f);
                var steepness = terrainData.GetSteepness(across, depth);
                if (steepness < SlopeMinSteepness || steepness > SlopeMaxSteepness)
                {
                    continue;
                }
                if (JungleTerrainGenerator.PathMask(across, depth, 0.05f) > 0.01f)
                {
                    continue;
                }
                PlaceRock(rockPrefabs, rockParent, terrain, new Vector2(across, depth), Random.Range(SlopeRockMinScale, SlopeRockMaxScale));
                placedOnSlopes++;
            }

            Selection.activeGameObject = rockParent;
        }

        [MenuItem("Gamora/Madusha/Tidy Jungle Rocks")]
        public static void Tidy()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
            {
                EditorUtility.DisplayDialog("Tidy Jungle Rocks", "Show the jungle Terrain first.", "OK");
                return;
            }

            var rocks = FindRockInstances();
            if (rocks.Count == 0)
            {
                EditorUtility.DisplayDialog("Tidy Jungle Rocks", "No rocks from " + RockFolder + " found in the scene.", "OK");
                return;
            }

            var rockParent = GameObject.Find(RockParentName);
            if (rockParent == null)
            {
                rockParent = new GameObject(RockParentName);
                rockParent.isStatic = true;
                Undo.RegisterCreatedObjectUndo(rockParent, "Tidy Jungle Rocks");
            }

            var size = terrain.terrainData.size;
            var origin = terrain.transform.position;

            foreach (var rock in rocks)
            {
                if (rock.transform.parent != rockParent.transform)
                {
                    Undo.SetTransformParent(rock.transform, rockParent.transform, "Tidy Jungle Rocks");
                }
                Undo.RecordObject(rock.transform, "Tidy Jungle Rocks");

                var position = rock.transform.position;
                var across = Mathf.Clamp01((position.x - origin.x) / size.x);
                var depth = Mathf.Clamp01((position.z - origin.z) / size.z);
                var pathCenter = JungleTerrainGenerator.PathCenter(depth);
                var offsetFromPath = (across - pathCenter) * size.x;
                if (Mathf.Abs(offsetFromPath) < PathRockMinOffset && depth < 0.97f)
                {
                    var side = offsetFromPath >= 0f ? 1f : -1f;
                    across = pathCenter + side * PathRockMinOffset / size.x;
                    position.x = origin.x + across * size.x;
                }

                var scale = rock.transform.localScale.x;
                position.y = terrain.SampleHeight(position) + origin.y - SinkPerScale * scale;
                rock.transform.position = position;

                var euler = rock.transform.eulerAngles;
                if (Mathf.Approximately(euler.x, 0f) && Mathf.Approximately(euler.z, 0f))
                {
                    rock.transform.rotation = Quaternion.Euler(Random.Range(-MaxTilt, MaxTilt), Random.Range(0f, 360f), Random.Range(-MaxTilt, MaxTilt));
                }
                rock.isStatic = true;
            }

            Selection.activeGameObject = rockParent;
        }

        private static List<GameObject> FindRockInstances()
        {
            var rocks = new List<GameObject>();
            foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var candidate = transform.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(candidate))
                {
                    continue;
                }
                var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(candidate);
                var sourcePath = source != null ? AssetDatabase.GetAssetPath(source) : string.Empty;
                if (sourcePath.StartsWith(RockFolder))
                {
                    rocks.Add(candidate);
                }
            }
            return rocks;
        }

        private static List<GameObject> LoadRockPrefabs()
        {
            var prefabs = new List<GameObject>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { RockFolder }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab != null)
                {
                    prefabs.Add(prefab);
                }
            }
            return prefabs;
        }

        private static GameObject GetOrCreateParent()
        {
            var existing = GameObject.Find(RockParentName);
            if (existing != null)
            {
                return existing;
            }
            var rockParent = new GameObject(RockParentName);
            rockParent.isStatic = true;
            Undo.RegisterCreatedObjectUndo(rockParent, "Add More Jungle Rocks");
            return rockParent;
        }

        private static GameObject RecreateParent()
        {
            var existing = GameObject.Find(RockParentName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }
            var rockParent = new GameObject(RockParentName);
            rockParent.isStatic = true;
            Undo.RegisterCreatedObjectUndo(rockParent, "Scatter Jungle Rocks");
            return rockParent;
        }

        private static void PlaceRock(List<GameObject> rockPrefabs, GameObject rockParent, Terrain terrain, Vector2 normalizedPosition, float scale)
        {
            var size = terrain.terrainData.size;
            var origin = terrain.transform.position;
            var worldPosition = new Vector3(
                origin.x + Mathf.Clamp01(normalizedPosition.x) * size.x,
                0f,
                origin.z + Mathf.Clamp01(normalizedPosition.y) * size.z);
            worldPosition.y = terrain.SampleHeight(worldPosition) + origin.y - SinkPerScale * scale;

            var prefab = rockPrefabs[Random.Range(0, rockPrefabs.Count)];
            var rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rockParent.transform);
            Undo.RegisterCreatedObjectUndo(rock, "Place Jungle Rock");
            rock.transform.SetPositionAndRotation(
                worldPosition,
                Quaternion.Euler(Random.Range(-MaxTilt, MaxTilt), Random.Range(0f, 360f), Random.Range(-MaxTilt, MaxTilt)));
            rock.transform.localScale = Vector3.one * scale;
            rock.isStatic = true;
        }
    }
}
