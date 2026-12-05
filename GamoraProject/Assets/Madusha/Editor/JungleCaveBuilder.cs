using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Editor
{
    public static class JungleCaveBuilder
    {
        private const string CaveObjectName = "Cave";
        private const string CaveMaterialPath = "Assets/Madusha/Materials/Mat_Cave_Rock.mat";
        private const string CaveMeshPath = "Assets/Madusha/Meshes/CaveTunnel.asset";
        private const string CaveTexturePath = "Assets/JC_StylizedRocks_Lite/Textures/T_Rocks_01_Base.png";
        private const float MouthDepth = 0.83f;
        private const float SampleSpacing = 1.2f;
        private const float TunnelHalfWidth = 3f;
        private const float TunnelHeight = 4.5f;
        private const float ChamberWidthScale = 2.3f;
        private const float ChamberHeightScale = 1.6f;
        private static readonly float[] ChamberAlongFractions = { 0.36f, 0.93f };   // rest camp chamber, fuse chamber
        private const float ChamberSpread = 6f;
        private const int ArchSegments = 10;
        private const float WallJitter = 0.18f;
        private const float PassHalfWidth = 18f;
        private const float PassBlendWidth = 10f;
        private const float WallSlope = 3.5f;
        private const float MaxWallRise = 30f;
        private const float CoverThickness = 3f;
        private const float CoverStartAlong = 5f;
        private const float MouthHoleAlong = 7f;
        private const float LightSpacing = 9f;
        private const float LightRange = 9f;
        private const float LightIntensity = 2.5f;
        private const float TextureScale = 4f;

        private static readonly Vector2[] ControlOffsets =
        {
            new Vector2(0f, -3f),
            new Vector2(0f, 4f),
            new Vector2(5f, 10f),
            new Vector2(14f, 14f),
            new Vector2(24f, 15f),
            new Vector2(32f, 18f),
            new Vector2(38f, 21f),
            // extension: turns back and runs down into the side mountain to a second chamber
            new Vector2(45f, 19f),
            new Vector2(49f, 12f),
            new Vector2(50f, 4f),
            new Vector2(48f, -3f)
        };

        private struct TunnelSample
        {
            public Vector3 Center;
            public Vector3 Right;
            public float Along;
            public float HalfWidth;
            public float Height;
        }

        [MenuItem("Gamora/Madusha/Build Cave")]
        public static void Build()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
            {
                EditorUtility.DisplayDialog("Build Cave", "Show the jungle Terrain first.", "OK");
                return;
            }

            var terrainData = terrain.terrainData;
            var size = terrainData.size;
            var origin = terrain.transform.position;

            Undo.RegisterCompleteObjectUndo(terrainData, "Build Cave");

            var mouthAcross = JungleTerrainGenerator.PathCenter(MouthDepth);
            var mouth = new Vector3(origin.x + mouthAcross * size.x, 0f, origin.z + MouthDepth * size.z);
            var floorHeight = terrain.SampleHeight(mouth) + origin.y;
            mouth.y = floorHeight;

            var samples = BuildSamples(mouth);

            var resolution = terrainData.heightmapResolution;
            var heights = terrainData.GetHeights(0, 0, resolution, resolution);
            RaiseBackWall(heights, resolution, size, origin, mouth, floorHeight);
            EnsureCover(heights, resolution, size, origin, samples, floorHeight);
            terrainData.SetHeights(0, 0, heights);

            CutMouthHoles(terrainData, size, origin, samples, floorHeight);

            var cave = RecreateCaveObject();
            var material = GetOrCreateCaveMaterial();
            var mesh = SaveMesh(BuildTunnelMesh(samples));

            var tunnel = new GameObject("CaveTunnel");
            tunnel.transform.SetParent(cave.transform, false);
            tunnel.AddComponent<MeshFilter>().sharedMesh = mesh;
            tunnel.AddComponent<MeshRenderer>().sharedMaterial = material;
            tunnel.AddComponent<MeshCollider>().sharedMesh = mesh;
            tunnel.isStatic = true;

            AddLights(cave.transform, samples);
            AddMarkers(cave.transform, samples);

            EditorUtility.SetDirty(terrainData);
            EditorUtility.SetDirty(terrain);
            Selection.activeGameObject = cave;
        }

        private static List<TunnelSample> BuildSamples(Vector3 mouth)
        {
            var controlPoints = new List<Vector3>();
            foreach (var offset in ControlOffsets)
            {
                controlPoints.Add(new Vector3(mouth.x + offset.x, mouth.y, mouth.z + offset.y));
            }

            var dense = new List<Vector3>();
            for (var segment = 0; segment < controlPoints.Count - 1; segment++)
            {
                var previous = controlPoints[Mathf.Max(0, segment - 1)];
                var start = controlPoints[segment];
                var end = controlPoints[segment + 1];
                var next = controlPoints[Mathf.Min(controlPoints.Count - 1, segment + 2)];
                for (var step = 0; step < 20; step++)
                {
                    dense.Add(CatmullRom(previous, start, end, next, step / 20f));
                }
            }
            dense.Add(controlPoints[controlPoints.Count - 1]);

            var evenPoints = new List<Vector3> { dense[0] };
            var distanceSinceLast = 0f;
            for (var index = 1; index < dense.Count; index++)
            {
                distanceSinceLast += Vector3.Distance(dense[index - 1], dense[index]);
                if (distanceSinceLast >= SampleSpacing || index == dense.Count - 1)
                {
                    evenPoints.Add(dense[index]);
                    distanceSinceLast = 0f;
                }
            }

            var totalLength = 0f;
            for (var index = 1; index < evenPoints.Count; index++)
            {
                totalLength += Vector3.Distance(evenPoints[index - 1], evenPoints[index]);
            }
            var chamberAlongs = new float[ChamberAlongFractions.Length];
            for (var c = 0; c < chamberAlongs.Length; c++) chamberAlongs[c] = totalLength * ChamberAlongFractions[c];

            var samples = new List<TunnelSample>();
            var along = 0f;
            for (var index = 0; index < evenPoints.Count; index++)
            {
                if (index > 0)
                {
                    along += Vector3.Distance(evenPoints[index - 1], evenPoints[index]);
                }
                var previous = evenPoints[Mathf.Max(0, index - 1)];
                var next = evenPoints[Mathf.Min(evenPoints.Count - 1, index + 1)];
                var tangent = next - previous;
                tangent.y = 0f;
                tangent.Normalize();
                var chamberBlend = 0f;
                foreach (var chamberAlong in chamberAlongs)
                    chamberBlend = Mathf.Max(chamberBlend, Mathf.Exp(-Mathf.Pow((along - chamberAlong) / ChamberSpread, 2f)));
                samples.Add(new TunnelSample
                {
                    Center = evenPoints[index],
                    Right = Vector3.Cross(Vector3.up, tangent).normalized,
                    Along = along,
                    HalfWidth = TunnelHalfWidth * Mathf.Lerp(1f, ChamberWidthScale, chamberBlend),
                    Height = TunnelHeight * Mathf.Lerp(1f, ChamberHeightScale, chamberBlend)
                });
            }
            return samples;
        }

        private static Vector3 CatmullRom(Vector3 previous, Vector3 start, Vector3 end, Vector3 next, float t)
        {
            var tSquared = t * t;
            var tCubed = tSquared * t;
            return 0.5f * (2f * start + (end - previous) * t + (2f * previous - 5f * start + 4f * end - next) * tSquared + (3f * start - previous - 3f * end + next) * tCubed);
        }

        private static void RaiseBackWall(float[,] heights, int resolution, Vector3 size, Vector3 origin, Vector3 mouth, float floorHeight)
        {
            for (var row = 0; row < resolution; row++)
            {
                var worldZ = origin.z + row / (float)(resolution - 1) * size.z;
                var distanceIn = worldZ - mouth.z;
                if (distanceIn <= 0f)
                {
                    continue;
                }
                for (var column = 0; column < resolution; column++)
                {
                    var worldX = origin.x + column / (float)(resolution - 1) * size.x;
                    var lateral = Mathf.Abs(worldX - mouth.x);
                    var mask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PassHalfWidth, PassHalfWidth + PassBlendWidth, lateral));
                    if (mask <= 0f)
                    {
                        continue;
                    }
                    var noise = (Mathf.PerlinNoise(worldX * 0.15f + 4.1f, worldZ * 0.15f + 9.3f) - 0.5f) * 4f;
                    var target = floorHeight - origin.y + Mathf.Min(distanceIn * WallSlope, MaxWallRise) + noise;
                    var current = heights[row, column] * size.y;
                    var raised = Mathf.Max(current, Mathf.Lerp(current, target, mask));
                    heights[row, column] = Mathf.Clamp01(raised / size.y);
                }
            }
        }

        private static void EnsureCover(float[,] heights, int resolution, Vector3 size, Vector3 origin, List<TunnelSample> samples, float floorHeight)
        {
            GetBounds(samples, TunnelHalfWidth * ChamberWidthScale + 6f, out var minimum, out var maximum);
            for (var row = 0; row < resolution; row++)
            {
                var worldZ = origin.z + row / (float)(resolution - 1) * size.z;
                if (worldZ < minimum.y || worldZ > maximum.y)
                {
                    continue;
                }
                for (var column = 0; column < resolution; column++)
                {
                    var worldX = origin.x + column / (float)(resolution - 1) * size.x;
                    if (worldX < minimum.x || worldX > maximum.x)
                    {
                        continue;
                    }
                    var nearest = FindNearest(samples, new Vector2(worldX, worldZ), out var lateral);
                    if (nearest.Along < CoverStartAlong)
                    {
                        continue;
                    }
                    var blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(nearest.HalfWidth + 1f, nearest.HalfWidth + 5f, lateral));
                    if (blend <= 0f)
                    {
                        continue;
                    }
                    var required = floorHeight - origin.y + nearest.Height + CoverThickness;
                    var current = heights[row, column] * size.y;
                    var covered = Mathf.Max(current, Mathf.Lerp(current, required, blend));
                    heights[row, column] = Mathf.Clamp01(covered / size.y);
                }
            }
        }

        private static void CutMouthHoles(TerrainData terrainData, Vector3 size, Vector3 origin, List<TunnelSample> samples, float floorHeight)
        {
            var holesResolution = terrainData.holesResolution;
            var holes = terrainData.GetHoles(0, 0, holesResolution, holesResolution);
            GetBounds(samples, TunnelHalfWidth + 2f, out var minimum, out var maximum);
            for (var row = 0; row < holesResolution; row++)
            {
                var depth = (row + 0.5f) / holesResolution;
                var worldZ = origin.z + depth * size.z;
                if (worldZ < minimum.y || worldZ > maximum.y)
                {
                    continue;
                }
                for (var column = 0; column < holesResolution; column++)
                {
                    var across = (column + 0.5f) / holesResolution;
                    var worldX = origin.x + across * size.x;
                    if (worldX < minimum.x || worldX > maximum.x)
                    {
                        continue;
                    }
                    var nearest = FindNearest(samples, new Vector2(worldX, worldZ), out var lateral);
                    if (nearest.Along > MouthHoleAlong || lateral > nearest.HalfWidth + 0.2f)
                    {
                        continue;
                    }
                    var surface = terrainData.GetInterpolatedHeight(across, depth) + origin.y;
                    if (surface > floorHeight + 0.15f && surface < floorHeight + nearest.Height + 1f)
                    {
                        holes[row, column] = false;
                    }
                }
            }
            terrainData.SetHoles(0, 0, holes);
        }

        private static void GetBounds(List<TunnelSample> samples, float padding, out Vector2 minimum, out Vector2 maximum)
        {
            minimum = new Vector2(float.MaxValue, float.MaxValue);
            maximum = new Vector2(float.MinValue, float.MinValue);
            foreach (var sample in samples)
            {
                minimum = Vector2.Min(minimum, new Vector2(sample.Center.x, sample.Center.z));
                maximum = Vector2.Max(maximum, new Vector2(sample.Center.x, sample.Center.z));
            }
            minimum -= Vector2.one * padding;
            maximum += Vector2.one * padding;
        }

        private static TunnelSample FindNearest(List<TunnelSample> samples, Vector2 point, out float lateral)
        {
            var best = samples[0];
            var bestDistance = float.MaxValue;
            for (var index = 0; index < samples.Count - 1; index++)
            {
                var start = new Vector2(samples[index].Center.x, samples[index].Center.z);
                var end = new Vector2(samples[index + 1].Center.x, samples[index + 1].Center.z);
                var segment = end - start;
                var lengthSquared = segment.sqrMagnitude;
                var t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared) : 0f;
                var closest = start + segment * t;
                var distance = Vector2.Distance(point, closest);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = new TunnelSample
                    {
                        Center = Vector3.Lerp(samples[index].Center, samples[index + 1].Center, t),
                        Right = samples[index].Right,
                        Along = Mathf.Lerp(samples[index].Along, samples[index + 1].Along, t),
                        HalfWidth = Mathf.Lerp(samples[index].HalfWidth, samples[index + 1].HalfWidth, t),
                        Height = Mathf.Lerp(samples[index].Height, samples[index + 1].Height, t)
                    };
                }
            }
            lateral = bestDistance;
            return best;
        }

        private static Mesh BuildTunnelMesh(List<TunnelSample> samples)
        {
            var ringSize = ArchSegments + 1;
            var rings = new Vector3[samples.Count][];
            var ringUvs = new Vector2[samples.Count][];
            for (var sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++)
            {
                var sample = samples[sampleIndex];
                rings[sampleIndex] = new Vector3[ringSize];
                ringUvs[sampleIndex] = new Vector2[ringSize];
                for (var pointIndex = 0; pointIndex < ringSize; pointIndex++)
                {
                    var angle = Mathf.PI * pointIndex / ArchSegments;
                    var isFloorEdge = pointIndex == 0 || pointIndex == ArchSegments;
                    var jitter = isFloorEdge ? 0f : (Hash(sampleIndex, pointIndex) - 0.5f) * 2f * WallJitter;
                    var sideways = Mathf.Cos(angle) * sample.HalfWidth * (1f + jitter);
                    var upwards = Mathf.Sin(angle) * sample.Height * (1f + jitter);
                    rings[sampleIndex][pointIndex] = sample.Center + sample.Right * sideways + Vector3.up * upwards;
                    ringUvs[sampleIndex][pointIndex] = new Vector2(sample.Along / TextureScale, angle * sample.HalfWidth / TextureScale);
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (var sampleIndex = 0; sampleIndex < samples.Count - 1; sampleIndex++)
            {
                var interior = samples[sampleIndex].Center + Vector3.up * samples[sampleIndex].Height * 0.45f;
                for (var pointIndex = 0; pointIndex < ringSize; pointIndex++)
                {
                    var nextPoint = (pointIndex + 1) % ringSize;
                    var nearA = rings[sampleIndex][pointIndex];
                    var nearB = rings[sampleIndex][nextPoint];
                    var farA = rings[sampleIndex + 1][pointIndex];
                    var farB = rings[sampleIndex + 1][nextPoint];
                    var uvNearA = ringUvs[sampleIndex][pointIndex];
                    var uvNearB = ringUvs[sampleIndex][nextPoint];
                    var uvFarA = ringUvs[sampleIndex + 1][pointIndex];
                    var uvFarB = ringUvs[sampleIndex + 1][nextPoint];
                    AddInwardTriangle(nearA, farA, farB, uvNearA, uvFarA, uvFarB, interior, vertices, normals, uvs, triangles);
                    AddInwardTriangle(nearA, farB, nearB, uvNearA, uvFarB, uvNearB, interior, vertices, normals, uvs, triangles);
                }
            }

            var lastSample = samples[samples.Count - 1];
            var lastRing = rings[samples.Count - 1];
            var capCenter = lastSample.Center + Vector3.up * lastSample.Height * 0.4f;
            var capInterior = lastSample.Center - (lastSample.Center - samples[samples.Count - 2].Center).normalized * 2f + Vector3.up * lastSample.Height * 0.4f;
            for (var pointIndex = 0; pointIndex < ringSize; pointIndex++)
            {
                var nextPoint = (pointIndex + 1) % ringSize;
                AddInwardTriangle(capCenter, lastRing[pointIndex], lastRing[nextPoint], Vector2.zero, Vector2.right, Vector2.up, capInterior, vertices, normals, uvs, triangles);
            }

            var mesh = new Mesh { name = "CaveTunnel", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddInwardTriangle(Vector3 first, Vector3 second, Vector3 third, Vector2 firstUv, Vector2 secondUv, Vector2 thirdUv, Vector3 interior, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
        {
            var normal = Vector3.Cross(second - first, third - first).normalized;
            var centroid = (first + second + third) / 3f;
            if (Vector3.Dot(normal, interior - centroid) < 0f)
            {
                (second, third) = (third, second);
                (secondUv, thirdUv) = (thirdUv, secondUv);
                normal = -normal;
            }
            var startIndex = vertices.Count;
            vertices.Add(first);
            vertices.Add(second);
            vertices.Add(third);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            uvs.Add(firstUv);
            uvs.Add(secondUv);
            uvs.Add(thirdUv);
            triangles.Add(startIndex);
            triangles.Add(startIndex + 1);
            triangles.Add(startIndex + 2);
        }

        private static void AddLights(Transform cave, List<TunnelSample> samples)
        {
            var lights = new GameObject("CaveLights");
            lights.transform.SetParent(cave, false);
            ColorUtility.TryParseHtmlString("#FF8A3D", out var torchColor);
            var nextLightAlong = 6f;
            var side = 1f;
            var lightNumber = 1;
            foreach (var sample in samples)
            {
                if (sample.Along < nextLightAlong)
                {
                    continue;
                }
                var lightObject = new GameObject("TorchLight_" + lightNumber);
                lightObject.transform.SetParent(lights.transform, false);
                lightObject.transform.position = sample.Center + sample.Right * side * sample.HalfWidth * 0.6f + Vector3.up * sample.Height * 0.65f;
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = torchColor;
                light.range = LightRange;
                light.intensity = LightIntensity;
                light.shadows = LightShadows.None;
                nextLightAlong += LightSpacing;
                side = -side;
                lightNumber++;
            }
        }

        private static void AddMarkers(Transform cave, List<TunnelSample> samples)
        {
            var widest = samples[0];
            var firstHalf = samples[samples.Count - 1].Along * 0.6f;   // the rest camp lives in the FIRST chamber
            foreach (var sample in samples)
            {
                if (sample.Along < firstHalf && sample.HalfWidth > widest.HalfWidth)
                {
                    widest = sample;
                }
            }
            var craftingSpot = new GameObject("CraftingSpot");
            craftingSpot.transform.SetParent(cave, false);
            craftingSpot.transform.position = widest.Center + Vector3.up * 0.05f;

            var exitSample = samples[Mathf.Max(0, samples.Count - 3)];
            var caveExit = new GameObject("CaveExit");
            caveExit.transform.SetParent(cave, false);
            caveExit.transform.position = exitSample.Center + Vector3.up * 0.05f;

            var entrance = new GameObject("CaveEntrance");
            entrance.transform.SetParent(cave, false);
            entrance.transform.position = samples[0].Center + Vector3.up * 0.05f;
        }

        private static GameObject RecreateCaveObject()
        {
            var existing = GameObject.Find(CaveObjectName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }
            var cave = new GameObject(CaveObjectName);
            Undo.RegisterCreatedObjectUndo(cave, "Build Cave");
            return cave;
        }

        private static Material GetOrCreateCaveMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(CaveMaterialPath);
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
            ColorUtility.TryParseHtmlString("#8C8278", out var tint);
            material.SetColor("_BaseColor", tint);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(CaveTexturePath);
            if (texture != null)
            {
                material.SetTexture("_BaseMap", texture);
            }
            material.SetFloat("_Smoothness", 0.05f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.doubleSidedGI = true;
            AssetDatabase.CreateAsset(material, CaveMaterialPath);
            return material;
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Madusha/Meshes"))
            {
                AssetDatabase.CreateFolder("Assets/Madusha", "Meshes");
            }
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(CaveMeshPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, CaveMeshPath);
                return mesh;
            }
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            return existing;
        }

        private static float Hash(int first, int second)
        {
            var value = Mathf.Sin(first * 12.9898f + second * 78.233f) * 43758.5453f;
            return value - Mathf.Floor(value);
        }
    }
}
