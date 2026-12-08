using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    public enum ArrivalStyle { None, WalkIn, WakeUp, Awaken }

    /// <summary>
    /// Per-scene look + arrival settings, applied at runtime by MadushaWorldFlow (the scene file itself is never changed).
    /// Lives in Assets/Madusha/Resources/MadushaWorld/&lt;SceneName&gt;_Look.asset
    /// </summary>
    [CreateAssetMenu(menuName = "Gamora/Madusha/Scene Look Profile", fileName = "Scene_Look")]
    public class SceneLookProfile : ScriptableObject
    {
        [Header("Arrival (first-person intro when the scene starts)")]
        public ArrivalStyle arrival = ArrivalStyle.WalkIn;
        public string title = "THE JUNGLE";
        public string subtitle = "Dusk";
        [Tooltip("How far behind the spawn point the player starts walking (metres).")]
        public float walkDistance = 7f;
        public float walkSeconds = 4.5f;
        [Tooltip("AudioLibrary path of a footstep sound, e.g. Footsteps/step_dirt_leaves_01")]
        public string footstep = "Footsteps/step_dirt_leaves_01";
        [Tooltip("Awaken: what the player suddenly remembers when they start moving (one line per memory fragment).")]
        [TextArea(3, 6)] public string memory = "";

        [Header("Cinematic colour grade")]
        public bool cinematic = true;
        [Range(-2f, 2f)] public float exposure = 0.1f;
        [Range(-50f, 50f)] public float contrast = 14f;
        [Range(-50f, 50f)] public float saturation = 6f;
        public Color colorFilter = Color.white;
        [Tooltip("Split toning: colour pushed into the shadows / highlights (film look).")]
        public Color shadowTint = new Color(0.36f, 0.46f, 0.52f);
        public Color highlightTint = new Color(0.62f, 0.52f, 0.4f);
        [Range(0f, 3f)] public float bloom = 0.55f;
        [Range(0f, 0.6f)] public float vignette = 0.3f;
        [Range(0f, 1f)] public float grain = 0.18f;
        [HideInInspector] public int version;

        [Header("Weather")]
        [Tooltip("0 = dry, 0.3 = drizzle, 0.6 = steady rain with some lightning, 1 = storm.")]
        [Range(0f, 1f)] public float rain = 0f;

        [Header("Fog")]
        public bool overrideFog;
        public Color fogColor = new Color(0.35f, 0.42f, 0.38f);
        [Range(0f, 0.08f)] public float fogDensity = 0.02f;

        [Header("Light")]
        public bool overrideAmbient;
        public Color ambientColor = new Color(0.45f, 0.5f, 0.45f);
        [Range(0.2f, 2f)] public float sunIntensityScale = 1f;

        [Header("Surface colours (match the jungle palette)")]
        [Tooltip("Every renderer whose material name contains 'materialName' gets this base colour (runtime copy only).")]
        public List<MaterialTint> tints = new();

        [Header("Performance")]
        [Tooltip("Renderers smaller than this (metres) stop casting shadows.")]
        public float noShadowBelow = 1.2f;

        [Serializable]
        public class MaterialTint
        {
            public string materialName = "Grass";
            public Color color = new Color(0.36f, 0.55f, 0.24f);
        }
    }
}
