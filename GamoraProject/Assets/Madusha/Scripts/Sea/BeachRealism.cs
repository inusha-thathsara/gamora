using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Turns the Beach into the realistic version while playing: new sea and sky, wet sand, real palms, trees, ferns and rocks, and the
    /// new shipwreck. The team's scene and models are only hidden, never changed: delete Resources/MadushaWorld/BeachRealism.asset to get the old look back.
    /// </summary>
    public static class BeachRealism
    {
        static readonly string[] Hidden = { "PalmTree_", "JungleTree_", "FernCluster_", "CoastalBoulder_", "BeachPebble_", "LowPolyCloud_", "Shipwreck_Root", "Debris_" };
        static readonly string[] NoCollider = { "CoastalBoulder_", "BeachPebble_", "Shipwreck_Root", "Debris_", "FernCluster_" };

        public static bool Apply(GameObject host, Transform dressing)
        {
            var set = BeachRealismSet.Load(); if (set == null || !set.Complete) return false;
            host.AddComponent<RealisticSea>().Init(set);

            var env = GameObject.Find("Beach_Environment");
            if (env != null)
                foreach (Transform t in env.transform)
                {
                    if (!Starts(t.name, Hidden)) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    if (Starts(t.name, NoCollider)) foreach (var c in t.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.enabled = false;
                }
            if (dressing != null) foreach (Transform t in dressing) if (t.name.StartsWith("Chunk_", StringComparison.Ordinal)) t.gameObject.SetActive(false);        // the old low-poly plants

            // the ground: same shape, smooth and with real sand; the far island gets jungle and rock
            foreach (var skin in UnityEngine.Object.FindObjectsByType<GroundSkin>())
            {
                if (skin.targetPath.EndsWith("BeachTerrain", StringComparison.Ordinal) && set.terrainMesh != null)
                { skin.GetComponent<MeshFilter>().sharedMesh = set.terrainMesh; skin.GetComponent<MeshRenderer>().sharedMaterials = new[] { set.ground }; }
                else if (skin.targetPath.EndsWith("VolcanicMountain", StringComparison.Ordinal)) Paint(skin.GetComponent<Renderer>(), set.mountain);
            }
            var far = GameObject.Find("VolcanicMountain"); if (far != null && far.TryGetComponent<Renderer>(out var fr)) Paint(fr, set.mountain);

            if (set.nature != null) UnityEngine.Object.Instantiate(set.nature).name = "Beach Nature (realistic)";
            if (set.wreck != null) UnityEngine.Object.Instantiate(set.wreck).name = "Shipwreck (realistic)";
            var fpc = UnityEngine.Object.FindAnyObjectByType<Gamora.Player.FirstPersonController>(); if (fpc != null) fpc.gameObject.AddComponent<PropPusher>();
            return true;
        }

        /// <summary>A natural colour grade instead of the green, high-contrast one (a copy: the asset is not changed).</summary>
        public static SceneLookProfile Tune(SceneLookProfile p)
        {
            if (p == null) return null;
            var c = UnityEngine.Object.Instantiate(p); c.name = p.name;
            c.exposure = 0.24f; c.contrast = 11f; c.saturation = 5f; c.colorFilter = new Color(1f, 0.985f, 0.96f); c.shadowTint = new Color(0.46f, 0.50f, 0.54f); c.highlightTint = new Color(0.535f, 0.51f, 0.475f);
            c.bloom = 0.45f; c.vignette = 0.22f; c.grain = 0.05f; c.overrideFog = false; c.overrideAmbient = false; c.sunIntensityScale = 1.3f; c.noShadowBelow = 0.5f; c.tints = new List<SceneLookProfile.MaterialTint>();
            return c;
        }

        static void Paint(Renderer r, Material m) { if (r == null || m == null) return; var a = r.sharedMaterials; for (int i = 0; i < a.Length; i++) a[i] = m; r.sharedMaterials = a; }
        static bool Starts(string n, string[] list) { foreach (var s in list) if (n.StartsWith(s, StringComparison.Ordinal)) return true; return false; }
    }
}
