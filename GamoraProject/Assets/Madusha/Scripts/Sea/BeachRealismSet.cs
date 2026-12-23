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
    }
}
