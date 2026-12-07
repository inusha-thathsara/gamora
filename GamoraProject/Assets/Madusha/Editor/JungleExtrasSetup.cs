using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Madusha;

namespace Gamora.Editor
{
    /// <summary>
    /// Gamora > Madusha > Set Up Jungle Extras : bag screen + carry limit, invisible walls at the map edge,
    ///                                           living pond water, then the performance pass.
    /// Gamora > Madusha > Optimise Jungle Performance : only the performance pass.
    /// Gamora > Madusha > REBUILD ALL (Jungle + Cave) : runs every Madusha setup in the right order.
    /// Only touches objects in the Jungle scene and assets in Assets/Madusha.
    /// </summary>
    public static class JungleExtrasSetup
    {
        const string Root = "JungleExtras";

        [MenuItem("Gamora/Madusha/REBUILD ALL (Jungle + Cave)", priority = 0)]
        public static void RebuildAll()
        {
            if (JungleTerrainGenerator.FindTargetTerrain() == null || GameObject.Find("CaveEntrance") == null)
            { EditorUtility.DisplayDialog("Rebuild All", "Open the Jungle scene first.", "OK"); return; }
            FoodModelBuilder.Build();
            JungleGameplaySetup.Build();
            JungleAtmosphereSetup.Build();
            CaveGameplaySetup.Build();
            Build();
            Debug.Log("REBUILD ALL done. Press Ctrl+S to save the scene.");
        }

        [MenuItem("Gamora/Madusha/Set Up Jungle Extras (bag, walls, water, optimise)")]
        public static void Build()
        {
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain == null) { EditorUtility.DisplayDialog("Jungle Extras", "Open the Jungle scene first.", "OK"); return; }
            MadushaEditorUtil.DeleteRoots(Root);
            var root = new GameObject(Root); Undo.RegisterCreatedObjectUndo(root, "Jungle Extras");

            // ---------- bag screen [Tab] + carry limit ----------
            var bag = root.AddComponent<MadushaInventoryUI>();
            bag.capacity = 12;
            bag.glintMaterial = MadushaEditorUtil.GlintMaterial();
            foreach (var id in new[] { "apple", "berries", "coconut", "cloth_scrap", "battery" })
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(JungleGameplaySetup.ModelFor(id));
                if (model != null) bag.dropModels.Add(new MadushaInventoryUI.DropModel { id = id, model = model });
            }

            // ---------- torch battery: drains while the torch is on, find batteries ----------
            root.AddComponent<TorchBattery>();

            // ---------- invisible walls at the edge of the map ----------
            var b = MapBounds(terrain);
            var walls = new GameObject("MapEdgeWalls"); walls.transform.SetParent(root.transform);
            float bottom = b.min.y - 20f, height = b.size.y + 220f;
            Wall(walls.transform, "Wall_West", new Vector3(b.min.x + 0.5f, bottom + height / 2, b.center.z), new Vector3(2f, height, b.size.z + 4f));
            Wall(walls.transform, "Wall_East", new Vector3(b.max.x - 0.5f, bottom + height / 2, b.center.z), new Vector3(2f, height, b.size.z + 4f));
            Wall(walls.transform, "Wall_South", new Vector3(b.center.x, bottom + height / 2, b.min.z + 0.5f), new Vector3(b.size.x + 4f, height, 2f));
            Wall(walls.transform, "Wall_North", new Vector3(b.center.x, bottom + height / 2, b.max.z - 0.5f), new Vector3(b.size.x + 4f, height, 2f));
            Warn(walls.transform, new Vector3(b.min.x + 4f, bottom + height / 2, b.center.z), new Vector3(3f, height, b.size.z));
            Warn(walls.transform, new Vector3(b.max.x - 4f, bottom + height / 2, b.center.z), new Vector3(3f, height, b.size.z));
            Warn(walls.transform, new Vector3(b.center.x, bottom + height / 2, b.min.z + 4f), new Vector3(b.size.x, height, 3f));
            Warn(walls.transform, new Vector3(b.center.x, bottom + height / 2, b.max.z - 4f), new Vector3(b.size.x, height, 3f));
            var dr = Object.FindAnyObjectByType<DeathRespawn>();
            if (dr != null) { Undo.RecordObject(dr, "fallY"); dr.fallY = b.min.y - 15f; }   // fell through / off the map -> back to checkpoint

            // ---------- living pond water ----------
            var pond = GameObject.Find("MurkyWater");
            if (pond != null)
            {
                GameObjectUtility.SetStaticEditorFlags(pond, 0);      // it animates, so it can't be static
                if (pond.GetComponent<LiveWater>() == null) Undo.AddComponent<LiveWater>(pond);
            }

            int n = Optimise();
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"Jungle extras: bag [Tab] (limit {bag.capacity}), map edge walls, living water. Optimised {n} things.");
        }

        [MenuItem("Gamora/Madusha/Optimise Jungle Performance")]
        public static void OptimiseMenu()
        {
            int n = Optimise();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"Optimised {n} things (lights, shadows, terrain, camera, materials).");
        }

        /// <summary>Cheaper lights + shadows, lighter terrain detail, shorter camera view (hidden by fog), GPU instancing.</summary>
        static int Optimise()
        {
            int n = 0;
            // 1) lights: only the sun casts shadows (hard shadows are much cheaper than soft)
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (!l.gameObject.scene.IsValid()) continue;
                Undo.RecordObject(l, "Optimise light");
                if (l.type == LightType.Directional) { if (l.shadows == LightShadows.Soft) { l.shadows = LightShadows.Hard; n++; } }
                else if (l.shadows != LightShadows.None) { l.shadows = LightShadows.None; n++; }
            }
            // 2) small objects don't need to cast shadows
            foreach (var rootName in new[] { "Plants", "JungleGameplay", "Rocks", "CaveGameplay", "CreepyPond", "JungleAtmosphere" })
            {
                var r = FindRoot(rootName); if (r == null) continue;
                foreach (var rend in r.GetComponentsInChildren<Renderer>(true))
                {
                    var s = rend.bounds.size;
                    if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < 1.2f && rend.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                    { Undo.RecordObject(rend, "Optimise shadows"); rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; n++; }
                }
            }
            // 3) rocks never move: let Unity batch them together
            var rocks = FindRoot("Rocks");
            if (rocks != null)
                foreach (var t in rocks.GetComponentsInChildren<Transform>(true))
                { GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic); n++; }
            // 4) terrain: draw less tiny detail far away
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            if (terrain != null)
            {
                Undo.RecordObject(terrain, "Optimise terrain");
                terrain.drawInstanced = true;
                terrain.heightmapPixelError = Mathf.Max(terrain.heightmapPixelError, 8f);
                terrain.basemapDistance = Mathf.Min(terrain.basemapDistance, 80f);
                terrain.detailObjectDistance = Mathf.Min(terrain.detailObjectDistance, 45f);
                terrain.detailObjectDensity = Mathf.Min(terrain.detailObjectDensity, 0.8f);
                terrain.treeDistance = Mathf.Min(terrain.treeDistance, 150f);
                terrain.treeBillboardDistance = Mathf.Min(terrain.treeBillboardDistance, 45f);
                n++;
            }
            // 5) player camera: the fog hides everything past ~150 m anyway
            var player = Object.FindAnyObjectByType<Gamora.Player.PlayerStats>();
            if (player != null)
                foreach (var cam in player.GetComponentsInChildren<Camera>(true))
                { Undo.RecordObject(cam, "Optimise camera"); cam.farClipPlane = Mathf.Min(cam.farClipPlane, 170f); n++; }
            if (!RenderSettings.fog) { RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.02f; }
            // 6) GPU instancing on our own materials
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Madusha" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null && !m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); n++; }
            }
            AssetDatabase.SaveAssets();
            return n;
        }

        // ---------- helpers ----------
        static Bounds MapBounds(Terrain t)
        {
            var size = t.terrainData.size; var o = t.transform.position;
            var b = new Bounds(o + size * 0.5f, size);
            var cave = GameObject.Find("CaveTunnel");                 // never wall off any part of the cave
            if (cave != null && cave.TryGetComponent<Renderer>(out var cr)) b.Encapsulate(cr.bounds);
            return b;
        }

        static void Wall(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var g = new GameObject(name); g.transform.SetParent(parent); g.transform.position = centre;
            g.AddComponent<BoxCollider>().size = size;
        }

        static void Warn(Transform parent, Vector3 centre, Vector3 size)
        {
            var g = new GameObject("EdgeWarning"); g.transform.SetParent(parent); g.transform.position = centre;
            var c = g.AddComponent<BoxCollider>(); c.size = size; c.isTrigger = true;
            g.AddComponent<EdgeWarning>();
        }

        static GameObject FindRoot(string name)
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) if (go.name == name) return go;
            return null;
        }
    }
}
