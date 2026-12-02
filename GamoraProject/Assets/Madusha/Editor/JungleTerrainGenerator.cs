using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    public static class JungleTerrainGenerator
    {
        private const float TerrainSize = 150f;
        private const float TerrainHeight = 40f;
        private const int HeightmapResolution = 513;
        private const float BaseHeight = 5f;
        private const float InteriorRise = 4f;
        private const float InteriorBumpHeight = 2.5f;
        private const float RidgeWidth = 0.22f;
        private const float SideMountainHeight = 24f;
        private const float BackMountainHeight = 34f;
        private const float EntranceMountainScale = 0.6f;
        private const float PathHalfWidth = 0.02f;
        private const float PathShoulderNear = 0.03f;
        private const float PathShoulderFar = 0.08f;
        private const float PathPaintSoftness = 0.005f;
        private const float PathDepth = 0.6f;
        private const float PathExitRise = 3f;
        private const float RockSlopeStart = 28f;
        private const float RockSlopeFull = 40f;
        private const int GrassLayerIndex = 0;
        private const int DirtLayerIndex = 1;
        private const int RockLayerIndex = 2;
        private const int MudLayerIndex = 3;
        private const float OvergrownEdgeSoftness = 0.03f;
        private const float PathWobble = 0.025f;
        private const float GrassPatchFrequency = 0.9f;
        private const float GrassPatchCoverage = 0.38f;
        private const float MudPatchFrequency = 0.55f;
        private const float MudPatchCoverage = 0.45f;

        [MenuItem("Gamora/Madusha/Generate Jungle Terrain")]
        public static void Generate()
        {
            var terrain = FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null)
            {
                EditorUtility.DisplayDialog("Generate Jungle Terrain", "Add a Terrain to the open scene first.", "OK");
                return;
            }

            var terrainData = terrain.terrainData;
            Undo.RegisterCompleteObjectUndo(terrainData, "Generate Jungle Terrain");

            terrainData.heightmapResolution = HeightmapResolution;
            terrainData.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);

            var resolution = terrainData.heightmapResolution;
            var heights = new float[resolution, resolution];
            var seed = new Vector2(Random.Range(0f, 1000f), Random.Range(0f, 1000f));

            for (var row = 0; row < resolution; row++)
            {
                var depth = row / (float)(resolution - 1);
                for (var column = 0; column < resolution; column++)
                {
                    var across = column / (float)(resolution - 1);
                    heights[row, column] = Mathf.Clamp01(SampleHeight(across, depth, seed) / TerrainHeight);
                }
            }

            terrainData.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(terrainData);
            EditorUtility.SetDirty(terrain);
        }

        [MenuItem("Gamora/Madusha/Paint Jungle Terrain")]
        public static void Paint()
        {
            var terrain = FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null)
            {
                EditorUtility.DisplayDialog("Paint Jungle Terrain", "Add a Terrain to the open scene first.", "OK");
                return;
            }

            var terrainData = terrain.terrainData;
            var layerCount = terrainData.alphamapLayers;
            if (layerCount < 3)
            {
                EditorUtility.DisplayDialog("Paint Jungle Terrain", "Add 3 Terrain Layers first, in this order: 1 Grass, 2 Dirt, 3 Rock.", "OK");
                return;
            }

            var undoTargets = new List<Object> { terrainData };
            undoTargets.AddRange(terrainData.alphamapTextures);
            Undo.RegisterCompleteObjectUndo(undoTargets.ToArray(), "Paint Jungle Terrain");

            var resolution = terrainData.alphamapResolution;
            var alphamaps = new float[resolution, resolution, layerCount];

            for (var row = 0; row < resolution; row++)
            {
                var depth = (row + 0.5f) / resolution;
                for (var column = 0; column < resolution; column++)
                {
                    var across = (column + 0.5f) / resolution;
                    var steepness = terrainData.GetSteepness(across, depth);
                    var rockWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RockSlopeStart, RockSlopeFull, steepness));
                    var worldX = across * terrainData.size.x;
                    var worldZ = depth * terrainData.size.z;
                    var edgeNoise = Mathf.PerlinNoise(worldX * 0.35f + 11.3f, worldZ * 0.35f + 7.9f);
                    var raggedSoftness = PathPaintSoftness + OvergrownEdgeSoftness * edgeNoise;
                    var wobble = (Mathf.PerlinNoise(worldX * 0.08f + 40.2f, worldZ * 0.08f + 17.6f) - 0.5f) * PathWobble;
                    var pathWeight = PathMask(across + wobble, depth, raggedSoftness);

                    var grassPatchNoise = Mathf.PerlinNoise(worldX * GrassPatchFrequency + 3.1f, worldZ * GrassPatchFrequency + 5.7f);
                    var grassInPath = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - GrassPatchCoverage, 1f - GrassPatchCoverage + 0.2f, grassPatchNoise));
                    pathWeight *= 1f - grassInPath * 0.85f;

                    var mudNoise = Mathf.PerlinNoise(worldX * MudPatchFrequency + 21.4f, worldZ * MudPatchFrequency + 2.2f);
                    var mudShare = layerCount > MudLayerIndex
                        ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - MudPatchCoverage, 1f - MudPatchCoverage + 0.25f, mudNoise))
                        : 0f;

                    var openGround = 1f - rockWeight;
                    var mudWeight = pathWeight * mudShare * openGround;
                    var dirtWeight = pathWeight * (1f - mudShare) * openGround;
                    var grassWeight = Mathf.Max(0f, 1f - rockWeight - dirtWeight - mudWeight);

                    alphamaps[row, column, GrassLayerIndex] = grassWeight;
                    alphamaps[row, column, DirtLayerIndex] = dirtWeight;
                    alphamaps[row, column, RockLayerIndex] = rockWeight;
                    if (layerCount > MudLayerIndex)
                    {
                        alphamaps[row, column, MudLayerIndex] = mudWeight;
                    }
                }
            }

            terrainData.SetAlphamaps(0, 0, alphamaps);
            EditorUtility.SetDirty(terrainData);
            EditorUtility.SetDirty(terrain);
        }

        public static Terrain FindTargetTerrain()
        {
            var selected = Selection.activeGameObject;
            if (selected != null && selected.TryGetComponent(out Terrain selectedTerrain))
            {
                return selectedTerrain;
            }
            if (Terrain.activeTerrain != null)
            {
                return Terrain.activeTerrain;
            }
            var allTerrains = Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return allTerrains.Length > 0 ? allTerrains[0] : null;
        }

        public static float PathCenter(float depth)
        {
            return 0.5f + 0.13f * Mathf.Sin(depth * Mathf.PI * 2.4f + 0.6f) + 0.03f * Mathf.Sin(depth * Mathf.PI * 6.1f);
        }

        public static float PathMask(float across, float depth, float shoulder)
        {
            var pathDistance = Mathf.Abs(across - PathCenter(depth));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth, PathHalfWidth + shoulder, pathDistance));
        }

        private static float SampleHeight(float across, float depth, Vector2 seed)
        {
            var groundLevel = BaseHeight + InteriorRise * depth;
            var interiorBumps = (Fbm(across * 4f + seed.x, depth * 4f + seed.y, 3) - 0.5f) * 2f * InteriorBumpHeight;
            var height = groundLevel + interiorBumps;

            var edgeDistance = Mathf.Min(across, 1f - across, 1f - depth);
            var ridgeNoise = Fbm(across * 3f + seed.y, depth * 3f + seed.x, 2);
            var ridgeWidth = RidgeWidth * (0.7f + 0.6f * ridgeNoise);
            var ridgeMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ridgeWidth, 0f, edgeDistance));

            var peakNoise = Fbm(across * 6f + seed.y, depth * 6f + seed.x, 4);
            var mountainHeight = Mathf.Lerp(SideMountainHeight, BackMountainHeight, Mathf.InverseLerp(0.3f, 1f, depth));
            mountainHeight *= Mathf.Lerp(EntranceMountainScale, 1f, Mathf.InverseLerp(0f, 0.3f, depth));
            mountainHeight *= 0.55f + 0.6f * peakNoise;
            height += mountainHeight * ridgeMask;

            var pathShoulder = Mathf.Lerp(PathShoulderNear, PathShoulderFar, Mathf.InverseLerp(0.6f, 1f, depth));
            var pathMask = PathMask(across, depth, pathShoulder);
            var pathHeight = groundLevel - PathDepth + PathExitRise * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, depth));

            return Mathf.Lerp(height, pathHeight, pathMask);
        }

        private static float Fbm(float x, float y, int octaves)
        {
            var total = 0f;
            var amplitude = 1f;
            var frequency = 1f;
            var amplitudeSum = 0f;
            for (var octave = 0; octave < octaves; octave++)
            {
                total += Mathf.PerlinNoise(x * frequency, y * frequency) * amplitude;
                amplitudeSum += amplitude;
                amplitude *= 0.5f;
                frequency *= 2f;
            }
            return total / amplitudeSum;
        }
    }
}
