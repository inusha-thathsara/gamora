using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Madusha
{
    /// <summary>One plant or rock of the realistic beach (made by the builder, placed when the scene starts).</summary>
    [Serializable] public struct NatureItem { public int mesh; public Vector3 position, scale; public float yaw; }

    /// <summary>All plants and rocks. They are merged into a few large meshes when the scene starts, so hundreds of them cost only a handful of draw calls.</summary>
    public class NatureField : MonoBehaviour
    {
        public Mesh[] meshes; public Material bark, leaves, rock; public int firstRock; public int firstPlant; public NatureItem[] items;
        const float Cell = 22f;
        readonly List<Mesh> _made = new();

        /// <summary>False if a plant or rock model, or a material, is missing.</summary>
        public bool Complete
        {
            get
            {
                if (bark == null || leaves == null || rock == null || meshes == null || items == null || items.Length == 0) return false;
                foreach (var it in items) if (it.mesh < 0 || it.mesh >= meshes.Length || meshes[it.mesh] == null) return false;
                return true;
            }
        }

        void Awake()
        {
            var cells = new Dictionary<(int, int, int), List<CombineInstance>>();
            foreach (var it in items)
            {
                var mesh = meshes[it.mesh]; if (mesh == null) continue;
                var m = Matrix4x4.TRS(it.position, Quaternion.Euler(0f, it.yaw, 0f), it.scale); bool isRock = it.mesh >= firstRock;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetIndexCount(s) == 0) continue;
                    var key = (Mathf.FloorToInt(it.position.x / Cell), Mathf.FloorToInt(it.position.z / Cell), isRock ? 2 : mesh.subMeshCount == 1 ? 1 : s);
                    if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = m });
                }
                if (isRock && Mathf.Max(it.scale.x, it.scale.z) > 0.8f)
                {
                    var g = new GameObject("Rock"); g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(it.position, Quaternion.Euler(0f, it.yaw, 0f)); g.transform.localScale = it.scale;
                    g.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
                else if (it.mesh < firstPlant && it.position.z < 60f)
                {
                    var g = new GameObject("Trunk"); g.transform.SetParent(transform, false); g.transform.position = it.position; var c = g.AddComponent<CapsuleCollider>(); c.radius = 0.34f * it.scale.x; c.height = 5f; c.center = Vector3.up * 2.2f;
                }
            }
            foreach (var kv in cells)
            {
                var mesh = new Mesh { name = "Nature", indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(kv.Value.ToArray(), true, true); mesh.UploadMeshData(true); _made.Add(mesh);
                var g = new GameObject("Nature " + kv.Key); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = kv.Key.Item3 == 0 ? bark : kv.Key.Item3 == 1 ? leaves : rock;
            }
        }

        void OnDestroy() { foreach (var m in _made) if (m != null) Destroy(m); }
    }
}
