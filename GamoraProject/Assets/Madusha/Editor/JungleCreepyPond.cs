using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    public static class JungleCreepyPond
    {
        private const string PondObjectName = "CreepyPond";
        private const string WaterMaterialPath = "Assets/Madusha/Materials/Mat_MurkyWater.mat";
        private const string WaterMeshPath = "Assets/Madusha/Meshes/PondWater.asset";
        private const float PondRadius = 8f;
        private const float PondDepth = 1.6f;
        private const float WaterBelowGround = 0.35f;
        private const float ShoreMudScale = 1.5f;
        private const float MinPathDistance = 15f;
        private const float MaxPathDistance = 26f;
        private const float MaxCenterSteepness = 12f;
        private const int OutlinePoints = 28;
        private const int ReedCount = 30;
        private const int DeadTreeCount = 4;
        private const int RockCount = 5;
        private const int MudLayerIndex = 3;

        [MenuItem("Gamora/Madusha/Build Creepy Pond")]
        public static void Build()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
            {
                EditorUtility.DisplayDialog("Build Creepy Pond", "Show the jungle Terrain first.", "OK");
                return;
            }

            if (!TryFindPondCenter(terrain, out var center))
            {
                EditorUtility.DisplayDialog("Build Creepy Pond", "Could not find a flat spot for the pond. Try again.", "OK");
                return;
            }

            var terrainData = terrain.terrainData;
            var undoTargets = new List<Object> { terrainData };
            undoTargets.AddRange(terrainData.alphamapTextures);
            Undo.RegisterCompleteObjectUndo(undoTargets.ToArray(), "Build Creepy Pond");

            var groundLevel = terrain.SampleHeight(center) + terrain.transform.position.y;
            var noiseSeed = Random.Range(0f, 100f);

            ClearPropsNear(center, PondRadius * 1.2f);
            DigBowl(terrain, center, groundLevel, noiseSeed);
            PaintMud(terrain, center, noiseSeed);

            var pond = RecreatePondObject(center);
            var waterLevel = groundLevel - WaterBelowGround;
            CreateWater(pond.transform, center, waterLevel, noiseSeed);
            CreateHazardTrigger(pond.transform, center, waterLevel);
            CreateEerieLight(pond.transform, center, waterLevel);
            Decorate(terrain, center, noiseSeed);

            EditorUtility.SetDirty(terrainData);
            Selection.activeGameObject = pond;
        }

        private static bool TryFindPondCenter(Terrain terrain, out Vector3 center)
        {
            var terrainData = terrain.terrainData;
            var size = terrainData.size;
            var origin = terrain.transform.position;
            for (var attempt = 0; attempt < 400; attempt++)
            {
                var depth = Random.Range(0.3f, 0.62f);
                var side = Random.value < 0.5f ? -1f : 1f;
                var distance = Random.Range(MinPathDistance, MaxPathDistance);
                var across = JungleTerrainGenerator.PathCenter(depth) + side * distance / size.x;
                if (across < 0.15f || across > 0.85f)
                {
                    continue;
                }
                if (terrainData.GetSteepness(across, depth) > MaxCenterSteepness)
                {
                    continue;
                }
                center = new Vector3(origin.x + across * size.x, 0f, origin.z + depth * size.z);
                center.y = terrain.SampleHeight(center) + origin.y;
                return true;
            }
            center = Vector3.zero;
            return false;
        }

        private static float OutlineRadius(float angle, float noiseSeed)
        {
            var noise = Mathf.PerlinNoise(Mathf.Cos(angle) * 1.3f + noiseSeed, Mathf.Sin(angle) * 1.3f + noiseSeed);
            return PondRadius * (0.75f + 0.5f * noise);
        }

        private static void DigBowl(Terrain terrain, Vector3 center, float groundLevel, float noiseSeed)
        {
            var terrainData = terrain.terrainData;
            var size = terrainData.size;
            var origin = terrain.transform.position;
            var resolution = terrainData.heightmapResolution;
            var reach = PondRadius * 1.4f;

            var minColumn = Mathf.Clamp(Mathf.FloorToInt((center.x - reach - origin.x) / size.x * (resolution - 1)), 0, resolution - 1);
            var maxColumn = Mathf.Clamp(Mathf.CeilToInt((center.x + reach - origin.x) / size.x * (resolution - 1)), 0, resolution - 1);
            var minRow = Mathf.Clamp(Mathf.FloorToInt((center.z - reach - origin.z) / size.z * (resolution - 1)), 0, resolution - 1);
            var maxRow = Mathf.Clamp(Mathf.CeilToInt((center.z + reach - origin.z) / size.z * (resolution - 1)), 0, resolution - 1);
            var width = maxColumn - minColumn + 1;
            var height = maxRow - minRow + 1;
            var heights = terrainData.GetHeights(minColumn, minRow, width, height);

            for (var row = 0; row < height; row++)
            {
                for (var column = 0; column < width; column++)
                {
                    var worldX = origin.x + (minColumn + column) / (float)(resolution - 1) * size.x;
                    var worldZ = origin.z + (minRow + row) / (float)(resolution - 1) * size.z;
                    var offset = new Vector2(worldX - center.x, worldZ - center.z);
                    var angle = Mathf.Atan2(offset.y, offset.x);
                    var edge = OutlineRadius(angle, noiseSeed);
                    var normalizedDistance = offset.magnitude / edge;
                    if (normalizedDistance >= 1.25f)
                    {
                        continue;
                    }
                    var drop = PondDepth * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 1.25f, normalizedDistance)));
                    var target = (groundLevel - origin.y - drop) / size.y;
                    heights[row, column] = Mathf.Min(heights[row, column], Mathf.Clamp01(target));
                }
            }
            terrainData.SetHeights(minColumn, minRow, heights);
        }

        private static void PaintMud(Terrain terrain, Vector3 center, float noiseSeed)
        {
            var terrainData = terrain.terrainData;
            if (terrainData.alphamapLayers <= MudLayerIndex)
            {
                return;
            }
            var size = terrainData.size;
            var origin = terrain.transform.position;
            var resolution = terrainData.alphamapResolution;
            var reach = PondRadius * ShoreMudScale * 1.3f;

            var minColumn = Mathf.Clamp(Mathf.FloorToInt((center.x - reach - origin.x) / size.x * resolution), 0, resolution - 1);
            var maxColumn = Mathf.Clamp(Mathf.CeilToInt((center.x + reach - origin.x) / size.x * resolution), 0, resolution - 1);
            var minRow = Mathf.Clamp(Mathf.FloorToInt((center.z - reach - origin.z) / size.z * resolution), 0, resolution - 1);
            var maxRow = Mathf.Clamp(Mathf.CeilToInt((center.z + reach - origin.z) / size.z * resolution), 0, resolution - 1);
            var width = maxColumn - minColumn + 1;
            var height = maxRow - minRow + 1;
            var alphamaps = terrainData.GetAlphamaps(minColumn, minRow, width, height);
            var layerCount = terrainData.alphamapLayers;

            for (var row = 0; row < height; row++)
            {
                for (var column = 0; column < width; column++)
                {
                    var worldX = origin.x + (minColumn + column + 0.5f) / resolution * size.x;
                    var worldZ = origin.z + (minRow + row + 0.5f) / resolution * size.z;
                    var offset = new Vector2(worldX - center.x, worldZ - center.z);
                    var edge = OutlineRadius(Mathf.Atan2(offset.y, offset.x), noiseSeed) * ShoreMudScale;
                    var mudAmount = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge * 0.8f, edge * 1.25f, offset.magnitude));
                    if (mudAmount <= 0f)
                    {
                        continue;
                    }
                    for (var layer = 0; layer < layerCount; layer++)
                    {
                        alphamaps[row, column, layer] *= 1f - mudAmount;
                    }
                    alphamaps[row, column, MudLayerIndex] += mudAmount;
                }
            }
            terrainData.SetAlphamaps(minColumn, minRow, alphamaps);
        }

        private static void CreateWater(Transform pond, Vector3 center, float waterLevel, float noiseSeed)
        {
            var vertices = new List<Vector3> { Vector3.zero };
            var triangles = new List<int>();
            for (var index = 0; index < OutlinePoints; index++)
            {
                var angle = index / (float)OutlinePoints * Mathf.PI * 2f;
                var radius = OutlineRadius(angle, noiseSeed) * 1.15f;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
            for (var index = 0; index < OutlinePoints; index++)
            {
                var current = index + 1;
                var next = (index + 1) % OutlinePoints + 1;
                triangles.Add(0);
                triangles.Add(next);
                triangles.Add(current);
            }

            var mesh = new Mesh { name = "PondWater" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var savedMesh = SaveMesh(mesh);

            var water = new GameObject("MurkyWater");
            water.transform.SetParent(pond, false);
            water.transform.position = new Vector3(center.x, waterLevel, center.z);
            water.AddComponent<MeshFilter>().sharedMesh = savedMesh;
            water.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateWaterMaterial();
            water.isStatic = true;
        }

        private static void CreateHazardTrigger(Transform pond, Vector3 center, float waterLevel)
        {
            var hazard = new GameObject("ToxicPondHazard");
            hazard.transform.SetParent(pond, false);
            hazard.transform.position = new Vector3(center.x, waterLevel, center.z);
            var trigger = hazard.AddComponent<CapsuleCollider>();
            trigger.isTrigger = true;
            trigger.radius = PondRadius * 0.85f;
            trigger.height = 4f;
            trigger.direction = 1;
        }

        private static void CreateEerieLight(Transform pond, Vector3 center, float waterLevel)
        {
            var lightObject = new GameObject("EerieGlow");
            lightObject.transform.SetParent(pond, false);
            lightObject.transform.position = new Vector3(center.x, waterLevel + 1.2f, center.z);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            ColorUtility.TryParseHtmlString("#7CFFB0", out var glowColor);
            light.color = glowColor;
            light.range = PondRadius * 1.6f;
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;
        }

        private static void Decorate(Terrain terrain, Vector3 center, float noiseSeed)
        {
            var reeds = LoadPrefabs(new[] { "Assets/PolyMount", "Assets/JC_StylizedNature_Lite" }, new[] { "grass", "plant" });
            var deadTrees = LoadPrefabs(new[] { "Assets/PolyMount", "Assets/Silver_Cats", "Assets/JC_StylizedNature_Lite" }, new[] { "deadtree", "stump", "branch", "mushroom" });
            var rocks = LoadPrefabs(new[] { "Assets/JC_StylizedRocks_Lite" }, new[] { "rock" });

            var plantGroup = GetOrCreateGroup("Plants");
            var treeGroup = GetOrCreateGroup("Trees");
            var rockGroup = GetOrCreateGroup("Rocks");

            PlaceRing(terrain, center, noiseSeed, reeds, ReedCount, plantGroup, 0.95f, 1.35f, 0.9f, 1.6f, 0.05f);
            PlaceRing(terrain, center, noiseSeed, deadTrees, DeadTreeCount, treeGroup, 1.25f, 1.7f, 1.1f, 1.8f, 0.15f);
            PlaceRing(terrain, center, noiseSeed, rocks, RockCount, rockGroup, 1.05f, 1.4f, 0.8f, 1.8f, 0.3f);
        }

        private static void PlaceRing(Terrain terrain, Vector3 center, float noiseSeed, List<GameObject> prefabs, int count, Transform group, float minRing, float maxRing, float minScale, float maxScale, float sink)
        {
            if (prefabs.Count == 0)
            {
                return;
            }
            var origin = terrain.transform.position;
            for (var index = 0; index < count; index++)
            {
                var angle = Random.Range(0f, Mathf.PI * 2f);
                var radius = OutlineRadius(angle, noiseSeed) * Random.Range(minRing, maxRing);
                var position = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                var scale = Random.Range(minScale, maxScale);
                position.y = terrain.SampleHeight(position) + origin.y - sink * scale;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[Random.Range(0, prefabs.Count)], group);
                Undo.RegisterCreatedObjectUndo(instance, "Build Creepy Pond");
                instance.transform.SetPositionAndRotation(position, Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f)));
                instance.transform.localScale *= scale;
                instance.isStatic = true;
            }
        }

        private static void ClearPropsNear(Vector3 center, float radius)
        {
            foreach (var groupName in new[] { "Trees", "Plants", "Rocks" })
            {
                var group = GameObject.Find(groupName);
                if (group == null)
                {
                    continue;
                }
                var doomed = new List<GameObject>();
                foreach (Transform child in group.transform)
                {
                    var offset = child.position - center;
                    offset.y = 0f;
                    if (offset.magnitude < radius)
                    {
                        doomed.Add(child.gameObject);
                    }
                }
                foreach (var prop in doomed)
                {
                    Undo.DestroyObjectImmediate(prop);
                }
            }
        }

        private static List<GameObject> LoadPrefabs(string[] folders, string[] keywords)
        {
            var prefabs = new List<GameObject>();
            var existingFolders = System.Array.FindAll(folders, AssetDatabase.IsValidFolder);
            if (existingFolders.Length == 0)
            {
                return prefabs;
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", existingFolders))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var lowerName = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                var matches = false;
                foreach (var keyword in keywords)
                {
                    if (lowerName.Contains(keyword))
                    {
                        matches = true;
                        break;
                    }
                }
                if (!matches || lowerName.Contains("terrain") || lowerName.Contains("cloud"))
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

        private static GameObject RecreatePondObject(Vector3 center)
        {
            var existing = GameObject.Find(PondObjectName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }
            var pond = new GameObject(PondObjectName);
            pond.transform.position = center;
            Undo.RegisterCreatedObjectUndo(pond, "Build Creepy Pond");
            return pond;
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
            Undo.RegisterCreatedObjectUndo(group, "Build Creepy Pond");
            return group.transform;
        }

        private static Material GetOrCreateWaterMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterialPath);
            if (material != null)
            {
                return material;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Madusha/Materials"))
            {
                AssetDatabase.CreateFolder("Assets/Madusha", "Materials");
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader != null ? shader : Shader.Find("Standard"));
            ColorUtility.TryParseHtmlString("#18241C", out var murkyColor);
            material.SetColor("_BaseColor", murkyColor);
            material.color = murkyColor;
            material.SetFloat("_Smoothness", 0.92f);
            material.SetFloat("_Metallic", 0.1f);
            AssetDatabase.CreateAsset(material, WaterMaterialPath);
            return material;
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Madusha/Meshes"))
            {
                AssetDatabase.CreateFolder("Assets/Madusha", "Meshes");
            }
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(WaterMeshPath);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(WaterMeshPath);
            }
            AssetDatabase.CreateAsset(mesh, WaterMeshPath);
            return mesh;
        }
    }
}
