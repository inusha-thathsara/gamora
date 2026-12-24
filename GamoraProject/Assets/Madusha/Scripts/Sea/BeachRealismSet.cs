using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>Everything the realistic beach needs, filled in by Gamora > Madusha > World > 5. Build Realistic Beach.
    /// If this asset is missing the beach simply looks the way it did before.</summary>
    public class BeachRealismSet : ScriptableObject
    {
        public Material sea, sky, ground, mountain, spray;
        public Texture2D shoreMap, noise;
        public Vector4 shoreRect;
        public float seaLevel = 0.05f;
        public Mesh terrainMesh;
        public GameObject nature, wreck, stormShip, stormReef;
        public GameObject[] floatingProps;

        static BeachRealismSet _set;
        public static BeachRealismSet Load() => _set != null ? _set : _set = Resources.Load<BeachRealismSet>(MadushaWorldFlow.Folder + "BeachRealism");
        public bool Complete => sea && sky && ground && shoreMap && noise && sea.shader.isSupported && sky.shader.isSupported;

        // Each part is checked before the original it replaces is hidden. If one is missing, only that part keeps the old look.
        public bool NatureReady => HasMeshes(nature) && nature.GetComponentInChildren<NatureField>(true) is NatureField f && f.Complete;
        public bool WreckReady => HasMeshes(wreck, "Ship_Wreck", "Ship_Wreck_Collider");
        public bool StormReady => spray && HasMeshes(stormShip, "Ship_Hull", "Ship_Body", "Ship_ForeTop", "Ship_MainTop") && HasMeshes(stormReef);

        /// <summary>True if every model in the prefab is there. (A prefab can still exist after its .fbx was deleted or failed to import: it is then invisible.)</summary>
        static bool HasMeshes(GameObject prefab, params string[] parts)
        {
            if (prefab == null) return false;
            var filters = prefab.GetComponentsInChildren<MeshFilter>(true); if (filters.Length == 0) return false;
            foreach (var f in filters) if (f.sharedMesh == null) return false;
            foreach (var part in parts) if (!System.Array.Exists(filters, f => f.name == part)) return false;
            return true;
        }
    }
}
