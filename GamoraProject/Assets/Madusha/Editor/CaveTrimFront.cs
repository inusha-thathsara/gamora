using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Trim Cave Front
    /// Cuts off the part of the cave tunnel that sticks out of the mountain, so the cave
    /// starts inside the hill. Always trims from the ORIGINAL tunnel mesh (CaveTunnel.asset),
    /// saves the result as CaveTunnel_Trimmed.asset, and updates the renderer + collider.
    /// Safe to run again with a different TrimAlong value.
    /// </summary>
    public static class CaveTrimFront
    {
        const string OriginalMeshPath = "Assets/Madusha/Meshes/CaveTunnel.asset";
        const string TrimmedMeshPath = "Assets/Madusha/Meshes/CaveTunnel_Trimmed.asset";
        // CaveEntrance is 3 m in front of the mountain face; the face rises ~3.5 m per metre.
        // Start the tunnel 1 m inside the face.
        public const float TrimAlong = 4.0f;

        [MenuItem("Gamora/Madusha/Trim Cave Front")]
        public static void Trim()
        {
            var entrance = GameObject.Find("CaveEntrance");
            var cave = GameObject.Find("Cave");
            var tunnel = GameObject.Find("CaveTunnel");
            var original = AssetDatabase.LoadAssetAtPath<Mesh>(OriginalMeshPath);
            if (entrance == null || cave == null || tunnel == null || original == null)
            {
                EditorUtility.DisplayDialog("Trim Cave Front", "Open the Jungle scene first (needs Cave, CaveTunnel, CaveEntrance).", "OK");
                return;
            }

            Vector3 fwd = cave.transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 start = entrance.transform.position;
            var tt = tunnel.transform;

            var verts = original.vertices;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            var along = new float[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var d = tt.TransformPoint(verts[i]) - start;
                along[i] = Vector3.Dot(d, fwd);
                // only the part right at the entrance can be cut: anything more than 10 m to the side
                // (e.g. the far end of the cave that curves back toward the front) is always kept
                if (Mathf.Abs(Vector3.Dot(d, right)) > 10f) along[i] = float.MaxValue;
            }

            var mesh = Object.Instantiate(original);
            mesh.name = "CaveTunnel_Trimmed";
            int kept = 0, removed = 0;
            for (int sm = 0; sm < original.subMeshCount; sm++)
            {
                var tris = original.GetTriangles(sm);
                var keep = new List<int>(tris.Length);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    if (Mathf.Max(along[a], Mathf.Max(along[b], along[c])) < TrimAlong) { removed++; continue; }
                    keep.Add(a); keep.Add(b); keep.Add(c); kept++;
                }
                mesh.SetTriangles(keep, sm);
            }
            mesh.RecalculateBounds();

            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(TrimmedMeshPath);
            if (existing != null)
            {
                // rebuild the existing asset properly so Unity also refreshes what it DRAWS
                existing.Clear();
                existing.indexFormat = mesh.indexFormat;
                existing.SetVertices(mesh.vertices);
                existing.SetNormals(mesh.normals);
                existing.SetUVs(0, mesh.uv);
                existing.subMeshCount = mesh.subMeshCount;
                for (int sm = 0; sm < mesh.subMeshCount; sm++) existing.SetTriangles(mesh.GetTriangles(sm), sm);
                existing.RecalculateBounds();
                existing.UploadMeshData(false);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else AssetDatabase.CreateAsset(mesh, TrimmedMeshPath);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(tunnel.GetComponent<MeshFilter>(), "Trim Cave Front");
            tunnel.GetComponent<MeshFilter>().sharedMesh = mesh;
            var col = tunnel.GetComponent<MeshCollider>();
            if (col != null) { Undo.RecordObject(col, "Trim Cave Front"); col.sharedMesh = null; col.sharedMesh = mesh; }

            // remove the rock pile from the previous attempt, if it's there
            var rocks = GameObject.Find("CaveMouth_Rocks");
            if (rocks != null) Undo.DestroyObjectImmediate(rocks);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(tunnel.scene);
            Debug.Log($"Cave front trimmed at {TrimAlong} m: kept {kept} triangles, removed {removed}.");
        }
    }
}
