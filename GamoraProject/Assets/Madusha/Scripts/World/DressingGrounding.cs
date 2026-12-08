using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gamora.Madusha
{
    public static class DressingGrounding
    {
        public static bool IsGroundMesh(Transform source) =>
            source.name is "BeachTerrain" or "CampTerrain" or "TowerSummitTerrain";

        public static void GroundScatter(Scene scene, Transform dressing)
        {
            var surfaces = new List<Collider>();
            var temporary = new List<MeshCollider>();
            try
            {
                var roots = scene.GetRootGameObjects();
                foreach (var root in roots)
                {
                    if (root.transform == dressing) continue;
                    surfaces.AddRange(root.GetComponentsInChildren<TerrainCollider>());
                    foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!IsGroundMesh(filter.transform) || filter.sharedMesh == null) continue;
                        var collider = filter.GetComponent<MeshCollider>();
                        if (collider == null || !collider.enabled || collider.sharedMesh != filter.sharedMesh)
                        {
                            collider = filter.gameObject.AddComponent<MeshCollider>();
                            collider.sharedMesh = filter.sharedMesh;
                            temporary.Add(collider);
                        }
                        surfaces.Add(collider);
                    }
                }
                if (surfaces.Count == 0) return;

                Physics.SyncTransforms();
                if (dressing != null)
                {
                    foreach (Transform chunk in dressing)
                    {
                        if (!chunk.name.StartsWith("Chunk_", System.StringComparison.Ordinal)) continue;
                        foreach (Transform group in chunk)
                            GroundGroup(group, surfaces, generated: true);
                    }
                }
                if (scene.name == "Jungle")
                {
                    foreach (var root in roots)
                        if (root.name is "Trees" or "Plants" or "Rocks")
                            GroundGroup(root.transform, surfaces, generated: false);
                }
            }
            finally
            {
                foreach (var collider in temporary)
                {
                    collider.enabled = false;
                    Object.Destroy(collider);
                }
            }
        }

        static void GroundGroup(Transform group, List<Collider> surfaces, bool generated)
        {
            foreach (Transform prop in group)
            {
                var position = prop.position;
                // Probe near the prop so terrain above an overhang cannot become its new ground.
                var ray = new Ray(position + Vector3.up * 0.6f, Vector3.down);
                var nearest = float.PositiveInfinity;
                var ground = default(RaycastHit);
                foreach (var surface in surfaces)
                {
                    if (surface.Raycast(ray, out var hit, 3.6f) && hit.distance < nearest)
                    {
                        ground = hit;
                        nearest = hit.distance;
                    }
                }
                if (nearest == float.PositiveInfinity)
                {
                    if (generated) prop.gameObject.SetActive(false);
                    continue;
                }

                if (position.y - ground.point.y > 0.12f)
                    prop.position = new Vector3(position.x, ground.point.y - 0.08f, position.z);
            }
        }
    }
}
