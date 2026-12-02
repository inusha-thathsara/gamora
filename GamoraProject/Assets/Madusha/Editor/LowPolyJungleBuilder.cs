using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Editor
{
    public static class LowPolyJungleBuilder
    {
        private const string RootFolder = "Assets/Madusha";
        private const string MaterialFolder = "Assets/Madusha/Materials";
        private const string MeshFolder = "Assets/Madusha/Meshes";
        private const string MeshAssetPath = "Assets/Madusha/Meshes/LowPolyJungle.asset";
        private const string JungleObjectName = "LowPolyJungle";
        private const float CellSize = 2.5f;
        private const float Jitter = 0.9f;
        private const float VerticalJitter = 0.6f;
        private const float DarkGrassChance = 0.45f;
        private const float RockSlopeAngle = 34f;
        private const float PathColorThreshold = 0.45f;
        private const int GrassSubmesh = 0;
        private const int GrassDarkSubmesh = 1;
        private const int DirtSubmesh = 2;
        private const int RockSubmesh = 3;
        private const int SubmeshCount = 4;

        [MenuItem("Gamora/Madusha/Build Low Poly Jungle")]
        public static void Build()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null || terrain.terrainData == null)
            {
                EditorUtility.DisplayDialog("Build Low Poly Jungle", "Generate the jungle terrain first.", "OK");
                return;
            }

            EnsureFolder(RootFolder, "Materials");
            EnsureFolder(RootFolder, "Meshes");

            var mesh = BuildMesh(terrain.terrainData);
            var savedMesh = SaveMesh(mesh);
            var materials = new[]
            {
                GetOrCreateMaterial("Mat_LP_Grass", "#5C8C3E"),
                GetOrCreateMaterial("Mat_LP_GrassDark", "#527F39"),
                GetOrCreateMaterial("Mat_LP_Dirt", "#8C7A5E"),
                GetOrCreateMaterial("Mat_LP_Rock", "#6E7072")
            };

            var jungle = GameObject.Find(JungleObjectName);
            if (jungle == null)
            {
                jungle = new GameObject(JungleObjectName);
                Undo.RegisterCreatedObjectUndo(jungle, "Build Low Poly Jungle");
            }
            else
            {
                Undo.RecordObject(jungle.transform, "Build Low Poly Jungle");
            }

            jungle.transform.SetPositionAndRotation(terrain.transform.position, Quaternion.identity);
            jungle.isStatic = true;

            var meshFilter = GetOrAdd<MeshFilter>(jungle);
            var meshRenderer = GetOrAdd<MeshRenderer>(jungle);
            var meshCollider = GetOrAdd<MeshCollider>(jungle);
            meshFilter.sharedMesh = savedMesh;
            meshRenderer.sharedMaterials = materials;
            meshCollider.sharedMesh = null;
            meshCollider.sharedMesh = savedMesh;

            Undo.RecordObject(terrain.gameObject, "Build Low Poly Jungle");
            terrain.gameObject.SetActive(false);

            EditorUtility.SetDirty(jungle);
            Selection.activeGameObject = jungle;
        }

        private static Mesh BuildMesh(TerrainData terrainData)
        {
            var size = terrainData.size;
            var cells = Mathf.Max(1, Mathf.RoundToInt(size.x / CellSize));
            var rowLength = cells + 1;
            var gridPoints = new Vector3[rowLength * rowLength];

            for (var z = 0; z <= cells; z++)
            {
                for (var x = 0; x <= cells; x++)
                {
                    var across = x / (float)cells;
                    var depth = z / (float)cells;
                    var onBorder = x == 0 || z == 0 || x == cells || z == cells;
                    if (!onBorder)
                    {
                        across += (Hash(x, z, 1) - 0.5f) * Jitter / size.x;
                        depth += (Hash(x, z, 2) - 0.5f) * Jitter / size.z;
                    }
                    var height = terrainData.GetInterpolatedHeight(across, depth);
                    if (!onBorder)
                    {
                        height += (Hash(x, z, 3) - 0.5f) * VerticalJitter;
                    }
                    gridPoints[z * rowLength + x] = new Vector3(across * size.x, height, depth * size.z);
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var submeshTriangles = new List<int>[SubmeshCount];
            for (var index = 0; index < SubmeshCount; index++)
            {
                submeshTriangles[index] = new List<int>();
            }

            for (var z = 0; z < cells; z++)
            {
                for (var x = 0; x < cells; x++)
                {
                    var bottomLeft = gridPoints[z * rowLength + x];
                    var bottomRight = gridPoints[z * rowLength + x + 1];
                    var topLeft = gridPoints[(z + 1) * rowLength + x];
                    var topRight = gridPoints[(z + 1) * rowLength + x + 1];

                    if ((x + z) % 2 == 0)
                    {
                        AddTriangle(bottomLeft, topLeft, topRight, size, vertices, normals, submeshTriangles);
                        AddTriangle(bottomLeft, topRight, bottomRight, size, vertices, normals, submeshTriangles);
                    }
                    else
                    {
                        AddTriangle(bottomLeft, topLeft, bottomRight, size, vertices, normals, submeshTriangles);
                        AddTriangle(bottomRight, topLeft, topRight, size, vertices, normals, submeshTriangles);
                    }
                }
            }

            var mesh = new Mesh { name = JungleObjectName, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount = SubmeshCount;
            for (var index = 0; index < SubmeshCount; index++)
            {
                mesh.SetTriangles(submeshTriangles[index], index);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTriangle(Vector3 first, Vector3 second, Vector3 third, Vector3 size, List<Vector3> vertices, List<Vector3> normals, List<int>[] submeshTriangles)
        {
            var normal = Vector3.Cross(second - first, third - first).normalized;
            var centroid = (first + second + third) / 3f;
            var submesh = PickSubmesh(normal, centroid.x / size.x, centroid.z / size.z);

            var startIndex = vertices.Count;
            vertices.Add(first);
            vertices.Add(second);
            vertices.Add(third);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            submeshTriangles[submesh].Add(startIndex);
            submeshTriangles[submesh].Add(startIndex + 1);
            submeshTriangles[submesh].Add(startIndex + 2);
        }

        private static int PickSubmesh(Vector3 normal, float across, float depth)
        {
            var slopeAngle = Vector3.Angle(normal, Vector3.up);
            if (slopeAngle > RockSlopeAngle)
            {
                return RockSubmesh;
            }
            if (JungleTerrainGenerator.PathMask(across, depth, 0.004f) > PathColorThreshold)
            {
                return DirtSubmesh;
            }
            var faceRandom = Hash(Mathf.RoundToInt(across * 10000f), Mathf.RoundToInt(depth * 10000f), 4);
            return faceRandom < DarkGrassChance ? GrassDarkSubmesh : GrassSubmesh;
        }

        private static float Hash(int x, int z, int salt)
        {
            var value = Mathf.Sin(x * 12.9898f + z * 78.233f + salt * 37.719f) * 43758.5453f;
            return value - Mathf.Floor(value);
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, MeshAssetPath);
                return mesh;
            }
            Undo.RecordObject(existing, "Build Low Poly Jungle");
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.subMeshCount = mesh.subMeshCount;
            for (var index = 0; index < mesh.subMeshCount; index++)
            {
                existing.SetTriangles(mesh.GetTriangles(index), index);
            }
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            return existing;
        }

        private static Material GetOrCreateMaterial(string materialName, string hexColor)
        {
            var path = MaterialFolder + "/" + materialName + ".mat";
            ColorUtility.TryParseHtmlString(hexColor, out var color);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                material.SetColor("_BaseColor", color);
                material.color = color;
                EditorUtility.SetDirty(material);
                return material;
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader != null ? shader : Shader.Find("Standard"));
            material.SetColor("_BaseColor", color);
            material.color = color;
            material.SetFloat("_Smoothness", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            if (target.TryGetComponent(out T existing))
            {
                return existing;
            }
            return Undo.AddComponent<T>(target);
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + folderName))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
