using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Gamora.Madusha;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Gamora.Editor
{
    /// <summary>
    /// Gamora > Madusha > World > ...
    /// Builds "dressing" for the team's scenes (Beach, ArmyCamp, TowerSite, MainMenu) WITHOUT editing their scene files:
    /// the scene is opened, plants / bushes / trees / rocks are scattered on its real ground with raycasts, and the result is
    /// saved as a prefab in Assets/Madusha/Resources/MadushaWorld/. At runtime MadushaWorldFlow spawns it on top of the scene.
    /// The scene itself is then re-opened, so nothing in it is ever saved.
    /// Also adds "walk out" triggers in front of each scene exit, and creates the per-scene look profiles.
    /// </summary>
    public static class WorldDressingBuilder
    {
        const string ResFolder = "Assets/Madusha/Resources/MadushaWorld";
        static readonly string[] TeamScenes = { "Beach", "ArmyCamp", "TowerSite", "MainMenu" };
        const float Cell = 2f, ChunkSize = 20f;

        // ---------- prefab sets (same nature packs as the jungle, so every scene matches) ----------
        static readonly string[] Grass = { "Grass3D_02", "Grass3D_08", "Grass3D_10", "Dandelion_02" };
        static readonly string[] Plants = { "Fern", "SM_Plant_01", "SM_Plant_02", "Plantain" };
        static readonly string[] Bushes = { "Shrub_03", "Shrub_18" };
        static readonly string[] Trees = { "TreeType1_07", "TreeType2_06", "TreeType5_3", "SM_Tree_01", "PalmType1_4" };
        static readonly string[] Palms = { "PalmType1_4" };
        static readonly string[] Details = { "MushroomType1_3", "SM_Mushroom_01", "Boletus_Edulis", "Branch_5", "SM_Branch_01", "Stump_03", "Stump" };
        static readonly string[] Driftwood = { "Branch_5", "SM_Branch_01" };
        static readonly string[] Rocks = { "Stone_3", "SM_Rock_01", "SM_Rocks_01", "SM_Rocks_02", "SM_Rocks_03", "SM_Rocks_04", "SM_Rocks_05" };
        static readonly string[] Packs = { "Assets/PolyMount", "Assets/JC_StylizedNature_Lite", "Assets/JC_StylizedRocks_Lite", "Assets/Silver_Cats" };

        enum Surface { None, Green, Sand, Dirt, Rocky }
        enum Kind { Grass, Plant, Bush, Tree, Detail, Rock }

        // ================= menus =================
        [MenuItem("Gamora/Madusha/World/1. Create Scene Look Profiles", priority = 1)]
        public static void CreateProfiles()
        {
            MadushaEditorUtil.EnsureFolder(ResFolder);
            // (surfaces are now real textures - see the ground skins - so no colour tints by default)
            Profile("Beach", ArrivalStyle.Awaken, "THE BEACH", "Day 1   -   washed ashore", "Footsteps/step_sand_01", null,
                    new Color(1f, 0.97f, 0.9f), new Color(0.35f, 0.47f, 0.55f), new Color(0.7f, 0.55f, 0.38f), 4f);
            Profile("Jungle", ArrivalStyle.WalkIn, "THE JUNGLE", "Dusk   -   something is watching", "Footsteps/step_dirt_leaves_01", null,
                    new Color(0.95f, 1f, 0.95f), new Color(0.3f, 0.45f, 0.42f), new Color(0.6f, 0.55f, 0.4f), 0f);
            Profile("ArmyCamp", ArrivalStyle.WalkIn, "ARMY CAMP", "The abandoned outpost", "Footsteps/step_dirt_leaves_01", null,
                    new Color(0.96f, 0.97f, 1f), new Color(0.33f, 0.42f, 0.5f), new Color(0.6f, 0.52f, 0.42f), -6f);
            Profile("TowerSite", ArrivalStyle.WalkIn, "THE RADIO TOWER", "The summit   -   last signal", "Footsteps/step_stone_cave_01", null,
                    new Color(0.88f, 0.93f, 1f), new Color(0.3f, 0.38f, 0.55f), new Color(0.58f, 0.52f, 0.46f), -10f, rain: 0.6f);
            Profile("MainMenu", ArrivalStyle.None, "", "", "", null,
                    new Color(1f, 0.86f, 0.72f), new Color(0.3f, 0.32f, 0.45f), new Color(0.8f, 0.55f, 0.35f), -12f);
            CreateCutsceneAssets();
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(ResFolder + "/Beach_Look.asset");
            Debug.Log("Scene look profiles are in " + ResFolder + ". Click one to change the title, arrival style, fog or surface colours.");
        }

        [MenuItem("Gamora/Madusha/World/2. Build Dressing for ALL Team Scenes", priority = 2)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string back = SceneManager.GetActiveScene().path;
            int total = 0;
            try
            {
                for (int i = 0; i < TeamScenes.Length; i++)
                {
                    string path = "Assets/Scenes/" + TeamScenes[i] + ".unity";
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) { Debug.LogWarning("Missing scene " + path); continue; }
                    EditorUtility.DisplayProgressBar("World dressing", "Dressing " + TeamScenes[i] + "...", i / (float)TeamScenes.Length);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    total += BuildFor(scene);
                }
                // the jungle only needs the walk-out at its cave exit
                var jungle = "Assets/Madusha/Scenes/Jungle.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(jungle) != null) BuildFor(EditorSceneManager.OpenScene(jungle, OpenSceneMode.Single), scatter: false);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);   // re-open = nothing in the team scenes is ever saved
            }
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("World dressing", $"Done: {total} plants, trees and rocks placed across the team scenes.\n\nPress Play from MainMenu (or any scene) to see them.\nThe team's scene files were not changed.", "OK");
        }

        [MenuItem("Gamora/Madusha/World/Build Dressing for Open Scene", priority = 3)]
        public static void BuildOpen()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.isDirty)
            { EditorUtility.DisplayDialog("World dressing", "This scene has unsaved changes. Re-open it without saving first, so your friend's scene stays untouched.", "OK"); return; }
            bool isJungle = scene.name == "Jungle";
            int n = BuildFor(scene, scatter: !isJungle);
            EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);       // drop any temporary changes
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("World dressing", $"{scene.name}: {n} objects placed. Use 'Preview Dressing in Open Scene' to look at it.", "OK");
        }

        [MenuItem("Gamora/Madusha/World/Preview Dressing in Open Scene (not saved)", priority = 4)]
        public static void Preview()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects()) if (go.name == "MadushaDressing (preview)") { Object.DestroyImmediate(go); return; }   // toggle off
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ResFolder + "/" + scene.name + "_Dressing.prefab");
            if (prefab == null) { EditorUtility.DisplayDialog("World dressing", "No dressing built for " + scene.name + " yet.", "OK"); return; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "MadushaDressing (preview)";
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;   // never written into the scene
            Debug.Log("Preview shown (it is NOT saved with the scene). Run the menu again to hide it.");
        }

        // ================= cutscene assets =================
        const string VoiceFolder = "Assets/Madusha/Resources/MadushaVoice";
        static void CreateCutsceneAssets()
        {
            // helicopter for the beach prologue (the team's model, referenced - not changed)
            var heliPath = ResFolder + "/Prologue_Helicopter.prefab";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Vehicles/LowPolyHelicopter.fbx");
            if (model != null && AssetDatabase.LoadAssetAtPath<GameObject>(heliPath) == null)
            {
                var root = new GameObject("Prologue_Helicopter");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                inst.transform.localPosition = Vector3.zero;
                foreach (var c in inst.GetComponentsInChildren<Collider>()) c.enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, heliPath);
                Object.DestroyImmediate(root);
            }
            // the jungle monkey (team's model, normalised to monkey size, standing on y = 0, facing +Z)
            SaveModelPrefab("Assets/Models/Characters/LowPolyMonkey.fbx", ResFolder + "/Jungle_Monkey.prefab", 0.75f, false);
            // a reef of big rocks for the shipwreck
            var rocksPath = ResFolder + "/Prologue_Rocks.prefab";
            var rockSet = Load(Rocks);
            if (rockSet.Count > 0)
            {
                var root = new GameObject("Prologue_Rocks");
                var rng = new System.Random(7);
                for (int i = 0; i < 7; i++)
                {
                    var src = rockSet[i % rockSet.Count];
                    var r = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
                    foreach (var c in r.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    float sc = 5f + (float)rng.NextDouble() * 5f;
                    r.transform.localScale = Vector3.one * sc;
                    r.transform.localPosition = new Vector3(((float)rng.NextDouble() - 0.5f) * 8f, (float)rng.NextDouble() * 1.5f, (i - 3) * 5.5f);
                    r.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f);
                }
                PrefabUtility.SaveAsPrefabAsset(root, rocksPath);
                Object.DestroyImmediate(root);
            }
            // rain drop material for cutscenes (copy of the URP particle material)
            var rainPath = ResFolder + "/RainDrop.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(rainPath) == null && MadushaEditorUtil.ParticleMaterial() != null)
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(MadushaEditorUtil.ParticleMaterial()), rainPath);
            // the voice script for ElevenLabs
            MadushaEditorUtil.EnsureFolder(VoiceFolder);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("VOICE LINES FOR ELEVENLABS");
            sb.AppendLine("Make each line in ElevenLabs, download it and save it in THIS folder with EXACTLY the file name shown (.mp3).");
            sb.AppendLine("Voices: 'You' = the survivor (young adult, tired, hurt, quiet). 'Radio' = military radio operator (calm, firm). Add a radio filter later if you like.");
            sb.AppendLine("Lines without a file still show as subtitles, so the game works before every voice is done.");
            sb.AppendLine();
            foreach (var kv in StoryLines.All) sb.AppendLine($"{kv.Key}.mp3   [{kv.Value.speaker}]   {kv.Value.text}");
            System.IO.File.WriteAllText(VoiceFolder + "/VOICE_LINES.txt", sb.ToString());
            AssetDatabase.ImportAsset(VoiceFolder + "/VOICE_LINES.txt");
        }

        /// <summary>Wraps a model (fbx or scene object copy) in a prefab: no colliders / scripts, scaled to a height (or not),
        /// base on y = 0, centred, longest side along +Z when 'alignLong'.</summary>
        static void SaveModelPrefab(string modelPath, string prefabPath, float height, bool alignLong)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            SaveWrapped(inst, prefabPath, height, alignLong, 0f);
        }

        static void SaveWrapped(GameObject inst, string prefabPath, float height, bool alignLong, float sinkFraction)
        {
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            var e = inst.transform.eulerAngles; inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, e.y, 0f));
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(prefabPath));
            inst.transform.SetParent(root.transform, true);
            var b = Bounds(inst);
            if (alignLong && b.size.x > b.size.z) { inst.transform.RotateAround(b.center, Vector3.up, 90f); b = Bounds(inst); }
            if (height > 0f && b.size.y > 0.001f) { inst.transform.localScale *= height / b.size.y; b = Bounds(inst); }
            inst.transform.position -= new Vector3(b.center.x, b.min.y + b.size.y * sinkFraction, b.center.z);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        // ================= building =================
        static int BuildFor(Scene scene, bool scatter = true)
        {
            Random.InitState(scene.name.GetHashCode());
            var temps = new List<GameObject>();
            var root = new GameObject(scene.name + "_Dressing") { hideFlags = HideFlags.DontSave };
            int placed = 0;
            try
            {
                var spawn = FindSpawn(out bool isMenu, out Camera menuCam);
                var gates = FindGates();
                var interest = FindInterestPoints();
                foreach (var g in gates) interest.Add(g.bounds.center);
                float waterY = FindWaterY(scene);

                if (scene.name == "Beach") SaveShip(scene);
                if (!isMenu && scene.name != "Jungle") placed += AddBoundaries(root.transform, scene, spawn, waterY, interest);
                if (scene.name == "ArmyCamp") placed += AddTents(root.transform, scene, interest);
                placed += AddSea(root.transform, scene, waterY, spawn);

                if (scatter)
                {
                    AddTempColliders(scene, temps);
                    Physics.SyncTransforms();
                    var area = FindArea(scene, spawn, isMenu);
                    var sets = LoadSets();
                    var chunks = new Dictionary<Vector2Int, Transform>();
                    var placedBig = new List<Vector3>();
                    for (float x = area.min.x; x < area.max.x; x += Cell)
                        for (float z = area.min.z; z < area.max.z; z += Cell)
                        {
                            var p = new Vector3(x + Random.Range(0f, Cell), area.max.y + 40f, z + Random.Range(0f, Cell));
                            if (isMenu && !InMenuView(menuCam, p)) continue;
                            if (!Physics.Raycast(p, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            if (hit.point.y < waterY) continue;
                            if (!isMenu && (hit.point.y < spawn.y - 8f || hit.point.y > spawn.y + 30f)) continue;   // ravines / far cliffs
                            var surf = Classify(hit);
                            if (surf == Surface.None) continue;
                            bool steep = hit.normal.y < 0.85f;                    // > ~32 degrees
                            placed += DressCell(root.transform, chunks, sets, hit, surf, steep, spawn, interest, placedBig, isMenu);
                        }
                    root.AddComponent<ChunkCuller>();
                    placed += AddGroundSkins(root.transform, scene);
                }

                if (!isMenu) placed += AddExitWalks(root.transform, gates, spawn);
                if (root.transform.childCount == 0) return 0;

                MadushaEditorUtil.EnsureFolder(ResFolder);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
                PrefabUtility.SaveAsPrefabAsset(root, ResFolder + "/" + scene.name + "_Dressing.prefab");
                Debug.Log($"[World] {scene.name}: {placed} objects -> {ResFolder}/{scene.name}_Dressing.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
                foreach (var t in temps) if (t != null) Object.DestroyImmediate(t);
                TempSources.Clear();
            }
            return placed;
        }

        static int DressCell(Transform root, Dictionary<Vector2Int, Transform> chunks, Dictionary<Kind, List<GameObject>> sets, RaycastHit hit,
                             Surface surf, bool steep, Vector3 spawn, List<Vector3> interest, List<Vector3> placedBig, bool isMenu)
        {
            // chance per 2x2 m cell
            float grass = 0, plant = 0, bush = 0, tree = 0, detail = 0, rock = 0;
            switch (surf)
            {
                case Surface.Green: grass = 0.32f; plant = 0.14f; bush = 0.045f; tree = 0.012f; detail = 0.02f; rock = 0.025f; break;
                case Surface.Sand:  grass = 0.05f; detail = 0.012f; rock = 0.02f; tree = 0.004f; break;
                case Surface.Dirt:  grass = 0.1f; plant = 0.03f; rock = 0.035f; detail = 0.01f; break;
                case Surface.Rocky: grass = 0.06f; rock = 0.05f; break;
            }
            if (steep) { grass *= 0.4f; plant = bush = tree = detail = 0f; }
            int n = 0;
            n += Try(Kind.Grass, grass, 0.25f); n += Try(Kind.Plant, plant, 0.45f); n += Try(Kind.Bush, bush, 0.8f);
            n += Try(Kind.Tree, tree, 1.4f); n += Try(Kind.Detail, detail, 0.4f); n += Try(Kind.Rock, rock, 0.6f);
            return n;

            int Try(Kind kind, float chance, float radius)
            {
                if (Random.value > chance) return 0;
                var list = kind == Kind.Tree && surf == Surface.Sand ? sets[Kind.Tree + 100] : kind == Kind.Detail && surf == Surface.Sand ? sets[Kind.Detail + 100] : sets[kind];
                if (list == null || list.Count == 0) return 0;
                var p = hit.point + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore)) return 0;
                if (Classify(h) == Surface.None) return 0;
                p = h.point;
                if (!isMenu && !ClearOfRoutes(kind, p, spawn, interest)) return 0;
                if (kind == Kind.Tree || kind == Kind.Bush)
                {
                    float space = kind == Kind.Tree ? 5f : 2.2f;
                    foreach (var q in placedBig) if ((q - p).sqrMagnitude < space * space) return 0;
                }
                if (Blocked(p, radius, h.collider)) return 0;
                if (Physics.Raycast(p + Vector3.up * 0.4f, Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore)) return 0;   // under a roof / tower / tent

                var prefab = list[Random.Range(0, list.Count)];
                var chunk = Chunk(root, chunks, p, kind);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, chunk);
                float tilt = kind == Kind.Tree ? 0f : kind == Kind.Rock ? 15f : 6f;
                var up = Vector3.Slerp(Vector3.up, h.normal, kind == Kind.Tree ? 0f : 0.6f);
                go.transform.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(Random.Range(-tilt, tilt), Random.Range(0f, 360f), Random.Range(-tilt, tilt)));
                float s = kind switch
                {
                    Kind.Tree => Random.Range(0.85f, 1.4f), Kind.Rock => Random.Range(0.5f, 1.5f),
                    Kind.Detail => Random.Range(0.9f, 1.5f), Kind.Grass => Random.Range(0.55f, 0.95f), _ => Random.Range(0.75f, 1.3f)
                };
                go.transform.localScale *= s;
                if (kind == Kind.Rock) go.transform.position -= Vector3.up * 0.2f * s;     // sink a little so they sit in the ground
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                    if (kind == Kind.Grass || kind == Kind.Plant || kind == Kind.Detail || (kind == Kind.Rock && s < 1f)) r.shadowCastingMode = ShadowCastingMode.Off;
                bool solid = kind == Kind.Tree || (kind == Kind.Rock && s >= 1f);
                var own = go.GetComponentsInChildren<Collider>();
                foreach (var c in own) c.enabled = solid;                                   // walk through grass and plants
                if (solid && own.Length == 0)
                {
                    if (kind == Kind.Tree) { var cap = go.AddComponent<CapsuleCollider>(); cap.radius = 0.35f / s; cap.height = 4f / s; cap.center = Vector3.up * 2f / s; }
                    else { var b = go.AddComponent<SphereCollider>(); b.radius = 0.45f; b.center = Vector3.up * 0.3f; }
                }
                if (kind == Kind.Tree || kind == Kind.Bush) placedBig.Add(p);
                return 1;
            }
        }

        static Transform Chunk(Transform root, Dictionary<Vector2Int, Transform> chunks, Vector3 p, Kind kind)
        {
            var key = new Vector2Int(Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.z / ChunkSize));
            if (!chunks.TryGetValue(key, out var c))
            {
                c = new GameObject($"Chunk_{key.x}_{key.y}").transform; c.SetParent(root, false);
                c.position = new Vector3((key.x + 0.5f) * ChunkSize, p.y, (key.y + 0.5f) * ChunkSize);
                var sway = new GameObject("Sway").transform; sway.SetParent(c, false);
                sway.gameObject.AddComponent<JungleWind>().swayDegrees = 5f;
                new GameObject("Still").transform.SetParent(c, false);
                var trees = new GameObject("Trees").transform; trees.SetParent(c, false);
                trees.gameObject.AddComponent<JungleWind>().swayDegrees = 1.6f;
                chunks[key] = c;
            }
            return c.Find(kind == Kind.Tree ? "Trees" : (kind == Kind.Plant || kind == Kind.Bush) ? "Sway" : "Still");
        }

        // ================= textured ground =================
        const string GroundMatFolder = "Assets/Madusha/Materials/Ground";
        const string SilverForest = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/Textures/Forest/";

        /// <summary>Copies every big ground mesh, gives it world-space UVs and the same hand-painted textures as the jungle.
        /// At runtime the copy is shown and the flat-coloured original is hidden.</summary>
        static int AddGroundSkins(Transform root, Scene scene)
        {
            var parent = new GameObject("GroundSkins").transform; parent.SetParent(root, false);
            int n = 0, idx = 0;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.hideFlags != HideFlags.None || go.name.StartsWith("MadushaDressing")) continue;   // our own objects
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || mr.hideFlags != HideFlags.None) continue;
                    var b = mr.bounds;
                    if (Mathf.Max(b.size.x, b.size.z) < 15f) continue;
                    var src = mr.sharedMaterials; var dst = new Material[src.Length]; bool any = false;
                    for (int i = 0; i < src.Length; i++) { dst[i] = GroundMaterial(src[i]); if (dst[i] != src[i]) any = true; }
                    if (!any) continue;
                    Mesh mesh;
                    try { mesh = SkinMesh(mf.sharedMesh, mf.transform); }
                    catch (Exception e) { Debug.LogWarning($"[World] can't texture {mr.name}: {e.Message}"); continue; }
                    mesh = MadushaEditorUtil.SaveMeshAsset(mesh, $"{ResFolder}/Meshes/{scene.name}_Ground_{idx++}_{Safe(mr.name)}.asset");
                    var g = new GameObject("Skin_" + mr.name); g.transform.SetParent(parent, false);
                    g.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    g.transform.localScale = mf.transform.lossyScale;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = dst;
                    r.shadowCastingMode = mr.shadowCastingMode; r.receiveShadows = mr.receiveShadows;
                    g.AddComponent<GroundSkin>().targetPath = PathOf(mr.transform);
                    n++;
                }
            }
            return n;
        }

        static Mesh SkinMesh(Mesh src, Transform t)
        {
            var verts = src.vertices; var normals = src.normals;
            if (verts == null || verts.Length == 0) throw new Exception("mesh has no readable vertices");
            if (normals == null || normals.Length != verts.Length) { src = UnityEngine.Object.Instantiate(src); src.RecalculateNormals(); normals = src.normals; }
            var uv = new Vector2[verts.Length];
            var m4 = t.localToWorldMatrix;
            for (int i = 0; i < verts.Length; i++)
            {
                var w = m4.MultiplyPoint3x4(verts[i]); var nw = m4.MultiplyVector(normals[i]).normalized;
                float ax = Mathf.Abs(nw.x), ay = Mathf.Abs(nw.y), az = Mathf.Abs(nw.z);
                uv[i] = ay >= 0.55f ? new Vector2(w.x, w.z) : ax > az ? new Vector2(w.z, w.y) : new Vector2(w.x, w.y);   // flat ground from above, cliffs from the side
            }
            var m = new Mesh { name = src.name + "_Textured", indexFormat = src.indexFormat };
            m.vertices = verts; m.normals = normals; m.uv = uv;
            var cols = src.colors; if (cols != null && cols.Length == verts.Length) m.colors = cols;
            m.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) m.SetTriangles(src.GetTriangles(s), s);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static Dictionary<string, Material> _groundMats;
        static Material GroundMaterial(Material orig)
        {
            if (orig == null) return null;
            string n = orig.name.ToLowerInvariant();
            if (Has(n, "foliage", "palm", "leaf", "trunk", "bark", "water", "ocean", "sky", "cloud", "concrete", "helipad", "metal", "wood", "tent", "sandbag", "marking", "beacon", "tower", "ship")) return orig;
            if (_groundMats == null) _groundMats = new Dictionary<string, Material>();
            string key = Has(n, "sand") ? (Has(n, "wet") ? "WetSand" : "Sand")
                       : Has(n, "jungle_ground", "forest") ? "Forest"
                       : Has(n, "grass", "green", "moss") ? "Grass"
                       : Has(n, "dirt", "path", "trail", "mud", "road") ? "Dirt"
                       : Has(n, "mountain_rock", "canyon", "cliff", "rock") ? "Rock" : null;
            if (key == null) return orig;
            if (_groundMats.TryGetValue(key, out var m) && m != null) return m;
            m = key switch
            {
                "Sand" => GroundMat("Sand", SandTexture(), null, 0.09f, new Color(1f, 0.98f, 0.95f), 0.1f),
                "WetSand" => GroundMat("WetSand", SandTexture(), null, 0.09f, new Color(0.72f, 0.64f, 0.52f), 0.5f),
                "Forest" => GroundMat("Forest", Tex(SilverForest + "Forest_Ground_d.png"), Tex(SilverForest + "Forest_Ground_n.png"), 0.2f, new Color(0.92f, 0.92f, 0.88f), 0.1f),
                "Grass" => GroundMat("Grass", Tex(SilverForest + "Forest_Grass_01_d.png"), Tex(SilverForest + "Forest_Grass_01_n.png"), 0.22f, new Color(0.9f, 0.95f, 0.88f), 0.08f),
                "Dirt" => GroundMat("Dirt", Tex(SilverForest + "Forest_Road_01_d.png"), Tex(SilverForest + "Forest_Road_01_n.png"), 0.25f, new Color(0.95f, 0.92f, 0.88f), 0.1f),
                _ => GroundMat("Rock", Tex("Assets/JC_StylizedRocks_Lite/Textures/T_Rocks_01_Base.png"), Tex("Assets/JC_StylizedRocks_Lite/Textures/T_Rocks_01_Normal.png"), 0.12f, new Color(0.85f, 0.85f, 0.82f), 0.15f),
            };
            _groundMats[key] = m;
            return m ?? orig;
        }

        static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        static Material GroundMat(string name, Texture2D albedo, Texture2D normal, float tiling, Color tint, float smooth)
        {
            if (albedo == null) return null;
            MadushaEditorUtil.EnsureFolder(GroundMatFolder);
            string path = GroundMatFolder + "/Mat_Ground_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Mat_Ground_" + name }; AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", albedo); m.SetColor("_BaseColor", tint);
            m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 0.8f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Generates a soft, natural, tileable sand texture once: pale warm sand, slow colour patches,
        /// faint wind ripples, fine grain and a few darker/lighter specks (shell bits, tiny pebbles).</summary>
        static Texture2D SandTexture()
        {
            const string path = "Assets/Madusha/Textures/T_Sand_Natural.png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t != null) return t;
            MadushaEditorUtil.EnsureFolder("Assets/Madusha/Textures");
            const int N = 1024;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            var px = new Color[N * N];
            var rng = new System.Random(5);
            const int G = 32;
            var grid = new float[G, G]; for (int i = 0; i < G; i++) for (int j = 0; j < G; j++) grid[i, j] = (float)rng.NextDouble();
            float Noise(float x, float y, int period)
            {
                float fx = x * period, fy = y * period; int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                float tx = Mathf.SmoothStep(0, 1, fx - x0), ty = Mathf.SmoothStep(0, 1, fy - y0);
                float Gv(int a, int b) => grid[((a % period) + period) % period, ((b % period) + period) % period];
                return Mathf.Lerp(Mathf.Lerp(Gv(x0, y0), Gv(x0 + 1, y0), tx), Mathf.Lerp(Gv(x0, y0 + 1), Gv(x0 + 1, y0 + 1), tx), ty);
            }
            float Fbm(float u, float v) => Noise(u, v, 4) * 0.5f + Noise(u, v, 8) * 0.25f + Noise(u, v, 16) * 0.15f + Noise(u, v, 32) * 0.1f;
            var light = new Color(0.93f, 0.86f, 0.71f); var warm = new Color(0.88f, 0.78f, 0.6f); var shade = new Color(0.8f, 0.7f, 0.53f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float patch = Fbm(u, v);
                    var c = Color.Lerp(warm, light, Mathf.SmoothStep(0.3f, 0.75f, patch));
                    float warp = Noise(u, v, 4) * 1.6f + Noise(u, v, 8) * 0.5f;
                    float ripple = Mathf.Sin((v * 10f + u * 2f + warp) * Mathf.PI * 2f);                 // 10 + 2 per tile: tileable
                    c = Color.Lerp(c, shade, Mathf.Clamp01(-ripple) * 0.12f * Noise(u + 0.3f, v, 4));     // very soft ripple shadows
                    c = Color.Lerp(c, light, Mathf.Clamp01(ripple) * 0.05f);
                    float grain = (float)rng.NextDouble();
                    c *= 0.95f + grain * 0.08f;
                    if (grain > 0.9985f) c = Color.Lerp(c, new Color(0.55f, 0.48f, 0.4f), 0.6f);           // tiny dark pebbles
                    else if (grain < 0.0015f) c = Color.Lerp(c, new Color(1f, 0.97f, 0.92f), 0.7f);        // shell bits
                    px[y * N + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var c = t; c != null; c = c.parent) parts.Insert(0, c.name);
            return string.Join("/", parts);
        }

        static string Safe(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"[^A-Za-z0-9_]", "_");

        // keep the routes between the spawn, items, crates and exits walkable and visible
        static bool ClearOfRoutes(Kind kind, Vector3 p, Vector3 spawn, List<Vector3> interest)
        {
            float clear = kind switch { Kind.Grass => 0.7f, Kind.Plant => 1.4f, Kind.Detail => 1.4f, _ => 2.8f };
            if (Flat(p - spawn).magnitude < (kind == Kind.Grass ? 2f : 5f)) return false;
            foreach (var q in interest)
            {
                if (Flat(p - q).magnitude < clear + 1.2f) return false;
                if (DistToSegment(Flat(p), Flat(spawn), Flat(q)) < clear) return false;
            }
            return true;
        }

        static bool Blocked(Vector3 p, float r, Collider ground)
        {
            foreach (var c in Physics.OverlapSphere(p + Vector3.up * (r + 0.15f), r, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c == ground || c is TerrainCollider) continue;
                var b = c.bounds;
                if (Mathf.Max(b.size.x, b.size.z) > 8f && b.max.y < p.y + 1.2f) continue;        // another piece of ground
                return true;                                                                     // a prop, wall, tent, crate...
            }
            return false;
        }

        static Surface Classify(RaycastHit hit)
        {
            if (hit.collider is TerrainCollider) return Surface.Green;
            var source = TempSources.TryGetValue(hit.collider, out var renderer) ? renderer.transform : hit.collider.transform;
            if (!DressingGrounding.IsGroundMesh(source)) return Surface.None;
            var b = hit.collider.bounds;
            if (Mathf.Max(b.size.x, b.size.z) < 12f) return Surface.None;             // a prop, roof, crate, rock...
            var mat = MaterialAt(hit);
            string n = mat != null ? mat.name.ToLowerInvariant() : hit.collider.name.ToLowerInvariant();
            if (Has(n, "water", "ocean", "sky", "cloud", "concrete", "helipad", "metal", "wood", "tent", "sandbag", "drum", "ship", "beacon", "tower", "marking",
                       "foliage", "palm", "leaf", "trunk", "bark", "coconut", "fern")) return Surface.None;       // plants are not ground
            if (Has(n, "sand")) return Surface.Sand;
            if (Has(n, "rock", "stone", "cliff", "canyon")) return Surface.Rocky;
            if (Has(n, "dirt", "mud", "path", "trail", "road")) return Surface.Dirt;
            if (Has(n, "grass", "green", "jungle", "forest", "ground", "terrain", "moss")) return Surface.Green;
            return Surface.Dirt;
        }

        static Material MaterialAt(RaycastHit hit)
        {
            Renderer r = hit.collider.GetComponent<Renderer>();
            if (TempSources.TryGetValue(hit.collider, out var src)) r = src;
            if (r == null) return null;
            var mats = r.sharedMaterials;
            if (mats.Length == 1) return mats[0];
            var mc = hit.collider as MeshCollider;
            if (mc == null || mc.sharedMesh == null || hit.triangleIndex < 0) return mats.Length > 0 ? mats[0] : null;
            int idx = hit.triangleIndex * 3;
            var mesh = mc.sharedMesh;
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
            {
                var d = mesh.GetSubMesh(s);
                if (idx >= d.indexStart && idx < d.indexStart + d.indexCount) return mats[s];
            }
            return mats[0];
        }

        // scenes without colliders (main menu): temporary invisible copies, never saved
        static readonly Dictionary<Collider, Renderer> TempSources = new();
        static void AddTempColliders(Scene scene, List<GameObject> temps)
        {
            int existing = 0;
            foreach (var go in scene.GetRootGameObjects()) existing += go.GetComponentsInChildren<Collider>().Length;
            if (existing > 10) return;
            foreach (var go in scene.GetRootGameObjects())
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<Renderer>();
                    if (r == null || mf.sharedMesh == null) continue;
                    var t = new GameObject("TempCollider") { hideFlags = HideFlags.HideAndDontSave };
                    t.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    t.transform.localScale = mf.transform.lossyScale;
                    var mc = t.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                    TempSources[mc] = r;
                    temps.Add(t);
                }
        }

        // ---------- scene facts ----------
        static Vector3 FindSpawn(out bool isMenu, out Camera menuCam)
        {
            var fpc = Object.FindAnyObjectByType<Gamora.Player.FirstPersonController>();
            menuCam = null; isMenu = fpc == null;
            if (fpc != null) return fpc.transform.position;
            menuCam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            return menuCam != null ? menuCam.transform.position : Vector3.zero;
        }

        static bool InMenuView(Camera cam, Vector3 p)
        {
            if (cam == null) return false;
            var flat = new Vector3(p.x, cam.transform.position.y, p.z);
            if ((flat - cam.transform.position).magnitude > 90f) return false;
            // check a few heights: is the ground below this point in view?
            for (float y = -30f; y <= 10f; y += 10f)
            {
                var v = cam.WorldToViewportPoint(new Vector3(p.x, cam.transform.position.y + y, p.z));
                if (v.z > 1f && v.x > -0.15f && v.x < 1.15f && v.y > -0.15f && v.y < 1.15f) return true;
            }
            return false;
        }

        static Bounds FindArea(Scene scene, Vector3 spawn, bool isMenu)
        {
            if (isMenu) return new Bounds(spawn, new Vector3(180f, 80f, 180f));
            bool any = false; var b = new Bounds();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (!go.name.StartsWith("Bound_")) continue;
                var c = go.GetComponent<Collider>(); if (c == null) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            if (!any) return new Bounds(spawn, new Vector3(140f, 80f, 140f));
            b.Expand(new Vector3(-4f, 60f, -4f));                       // stay inside the walls; tall so raycasts start above everything
            return b;
        }

        static float FindWaterY(Scene scene)
        {
            float y = float.NegativeInfinity;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) < 0) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) y = Mathf.Max(y, r.bounds.center.y + 0.5f);
            }
            return y;
        }

        static List<Vector3> FindInterestPoints()
        {
            var list = new List<Vector3>();
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
                if (mb is Gamora.World.IInteractable) list.Add(mb.transform.position);
            return list;
        }

        class Gate { public Bounds bounds; public ExitWalk.Need need; public string item; public string text; }
        static List<Gate> FindGates()
        {
            var list = new List<Gate>();
            Add("Gamora.World.JungleEntranceGate", ExitWalk.Need.Item, "torch", "Into the jungle...");
            Add("Gamora.World.TowerEntranceGate", ExitWalk.Need.FuelAndCable, "", "Up the mountain trail to the tower...");
            Add("Gamora.World.ArmyCampReturnGate", ExitWalk.Need.TowerActivated, "", "Back down to the camp...");
            Add("Gamora.Madusha.SceneExit", ExitWalk.Need.Item, "fuse", "");
            return list;

            void Add(string typeName, ExitWalk.Need need, string item, string text)
            {
                var t = Type.GetType(typeName + ", Assembly-CSharp");
                if (t == null) return;
                foreach (var o in Object.FindObjectsByType(t, FindObjectsInactive.Exclude))
                {
                    var c = ((Component)o).GetComponent<Collider>();
                    var b = c != null ? c.bounds : new Bounds(((Component)o).transform.position, Vector3.one * 3f);
                    list.Add(new Gate { bounds = b, need = need, item = item, text = text });
                }
            }
        }

        static int AddExitWalks(Transform root, List<Gate> gates, Vector3 spawn)
        {
            if (gates.Count == 0) return 0;
            var parent = new GameObject("ExitWalks").transform; parent.SetParent(root, false);
            foreach (var g in gates)
            {
                var dirIn = Flat(spawn - g.bounds.center); dirIn = dirIn.sqrMagnitude > 0.01f ? dirIn.normalized : Vector3.back;
                float ext = Mathf.Max(g.bounds.extents.x, g.bounds.extents.z);
                var t = new GameObject("ExitWalk").transform; t.SetParent(parent, false);
                t.position = new Vector3(g.bounds.center.x, g.bounds.min.y + 1.5f, g.bounds.center.z) + dirIn * (ext + 3.5f);
                t.rotation = Quaternion.LookRotation(-dirIn, Vector3.up);
                var box = t.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(ext * 2f + 3f, 3.5f, 2.5f);
                var ew = t.gameObject.AddComponent<ExitWalk>();
                ew.need = g.need; ew.itemId = g.item; ew.leavingText = g.text; ew.gatePoint = g.bounds.center;
            }
            return gates.Count;
        }

        // ================= the ship for the prologue (the beach's own shipwreck, rigged and loaded for the voyage) =================
        static void SaveShip(Scene scene)
        {
            Transform wreck = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Shipwreck_Root")) { wreck = t; break; }
                if (wreck != null) break;
            }
            if (wreck == null) { Debug.LogWarning("[World] No Shipwreck_Root in the Beach scene - the prologue will show the storm without a ship."); return; }
            var inst = Object.Instantiate(wreck.gameObject);
            inst.name = "Hull";
            inst.transform.SetPositionAndRotation(wreck.position, wreck.rotation); inst.transform.localScale = wreck.lossyScale;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            var e = inst.transform.eulerAngles; inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, e.y, 0f));   // stand it upright
            var root = new GameObject("Prologue_Ship");
            inst.transform.SetParent(root.transform, true);
            var b = Bounds(inst);
            if (b.size.x > b.size.z) { inst.transform.RotateAround(b.center, Vector3.up, 90f); b = Bounds(inst); }
            var bow = Find(inst.transform, "Bowsprit");                         // bow must point to +Z
            if (bow != null && Bounds(bow.gameObject).center.z < b.center.z) { inst.transform.RotateAround(b.center, Vector3.up, 180f); b = Bounds(inst); }
            if (b.size.z < 16f) { inst.transform.localScale *= 16f / Mathf.Max(1f, b.size.z); b = Bounds(inst); }   // a proper sea-going size
            inst.transform.position -= new Vector3(b.center.x, b.min.y + b.size.y * 0.22f, b.center.z);
            b = Bounds(inst);

            // the beach wreck has a broken, leaning mast and a hanging yard: stand them up again for the voyage
            var mastFix = Find(inst.transform, "MainMast"); var yardFix = Find(inst.transform, "Yardarm");
            if (mastFix != null) mastFix.localRotation = Quaternion.identity;
            if (yardFix != null && mastFix != null)
            {
                yardFix.localRotation = Quaternion.Euler(0f, 0f, 90f);                 // lying across the ship
                var mb = Bounds(mastFix.gameObject);
                var yb = Bounds(yardFix.gameObject);
                if (yb.size.z > yb.size.x) { yardFix.localRotation = Quaternion.Euler(0f, 90f, 0f) * yardFix.localRotation; yb = Bounds(yardFix.gameObject); }
                yardFix.position += new Vector3(mb.center.x - yb.center.x, mb.max.y - 1.3f - yb.center.y, mb.center.z - yb.center.z);
            }
            var deck = Find(inst.transform, "DeckPlank"); float deckY = deck != null ? Bounds(deck.gameObject).max.y : b.min.y + b.size.y * 0.35f;
            var mastT = Find(inst.transform, "MainMast"); var mast = mastT != null ? Bounds(mastT.gameObject) : new Bounds(new Vector3(0f, b.center.y, 0f), new Vector3(0.3f, b.size.y, 0.3f));
            var yardT = Find(inst.transform, "Yardarm"); var yard = yardT != null ? Bounds(yardT.gameObject) : new Bounds(new Vector3(mast.center.x, mast.max.y - 1f, mast.center.z), new Vector3(6f, 0.2f, 0.2f));
            float L = b.size.z, top = mast.max.y;
            var mastTop = new Vector3(mast.center.x, top, mast.center.z);
            var bowTip = bow != null ? new Vector3(0f, Bounds(bow.gameObject).max.y, Bounds(bow.gameObject).max.z) : new Vector3(0f, deckY + 1f, b.max.z);
            var stern = new Vector3(0f, deckY + 0.5f, b.min.z + 0.4f);

            var dress = new GameObject("Rigging").transform; dress.SetParent(root.transform, false);
            var sailMat = DoubleSided(MadushaEditorUtil.Lit("Mat_Ship_Sail", new Color(0.72f, 0.66f, 0.55f), 0.05f));
            var ropeMat = MadushaEditorUtil.Lit("Mat_Ship_Rope", new Color(0.22f, 0.18f, 0.12f), 0.05f);
            var wood = MadushaEditorUtil.Lit("Mat_Ship_Cargo", new Color(0.4f, 0.28f, 0.16f), 0.15f);
            var barrelMat = MadushaEditorUtil.Lit("Mat_Ship_Barrel", new Color(0.33f, 0.22f, 0.13f), 0.2f);
            var flagMat = DoubleSided(MadushaEditorUtil.Lit("Mat_Ship_Flag", new Color(0.55f, 0.08f, 0.06f), 0.05f));
            var glow = MadushaEditorUtil.UnlitGlow("Mat_Ship_LanternGlow", new Color(4f, 2.6f, 1f));

            // main sail under the yard, billowing forward, torn at the bottom
            float sailW = Mathf.Max(yard.size.x, yard.size.z, 5f) * 0.92f, sailTop = yard.center.y - 0.15f, sailH = Mathf.Max(2.5f, (sailTop - deckY) * 0.8f);
            Sail(dress, "MainSail", new Vector3(yard.center.x, sailTop, yard.center.z + 0.15f), sailW, sailH, 0.9f, true, sailMat);
            // a small top sail above the yard
            Sail(dress, "TopSail", new Vector3(mast.center.x, top - 0.4f, mast.center.z + 0.12f), sailW * 0.55f, Mathf.Max(1.2f, (top - 0.4f - sailTop) * 0.8f), 0.5f, false, sailMat);
            // jib: triangle from the mast top to the bowsprit
            // (no jib: from the side it read as a big flat slab)
            // ropes
            Rope(dress, mastTop, bowTip, ropeMat); Rope(dress, mastTop, stern + Vector3.up * 0.8f, ropeMat);
            foreach (var sx in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                    Rope(dress, mastTop + Vector3.down * (0.3f + i * 0.25f), new Vector3(sx * b.extents.x * 0.92f, deckY + 0.15f, mast.center.z + (i - 1) * 0.9f), ropeMat);
            foreach (var sx in new[] { -1f, 1f }) Rope(dress, new Vector3(yard.center.x + sx * sailW * 0.5f, sailTop, yard.center.z), stern + new Vector3(sx * b.extents.x * 0.6f, 0.6f, 0f), ropeMat);
            // flag
            Sail(dress, "Flag", mastTop + new Vector3(0f, 0.35f, -0.05f), 1.1f, 0.6f, 0.25f, false, flagMat).transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            // cargo on deck
            var rng = new System.Random(3);
            for (int i = 0; i < 7; i++)
            {
                float z = Mathf.Lerp(b.min.z + 2f, b.max.z - 3.5f, (float)rng.NextDouble()), x = ((float)rng.NextDouble() - 0.5f) * b.size.x * 0.5f;
                if (Mathf.Abs(z - mast.center.z) < 0.9f) z += 1.4f;
                if (i % 2 == 0) Box(dress, "Crate", new Vector3(x, deckY + 0.35f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 40f, 0f), Vector3.one * 0.7f, wood, false);
                else Cyl(dress, "Barrel", new Vector3(x, deckY + 0.45f, z), Quaternion.identity, new Vector3(0.6f, 0.45f, 0.6f), barrelMat);
            }
            // storm lanterns (bow, mast, stern) - light the deck at night
            foreach (var p in new[] { stern + Vector3.up * 1.6f, new Vector3(mast.center.x, deckY + 2.2f, mast.center.z + 0.25f), bowTip + Vector3.back * 1.5f + Vector3.down * 0.4f })
            {
                Box(dress, "Lantern", p, Quaternion.identity, new Vector3(0.2f, 0.3f, 0.2f), glow, false);
                var lg = new GameObject("LanternLight"); lg.transform.SetParent(dress, false); lg.transform.localPosition = p;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.35f); l.range = 9f; l.intensity = 3f; l.shadows = LightShadows.None;
                var ff = lg.AddComponent<FlameFlicker>(); ff.flameLight = l; ff.baseIntensity = 3f; ff.flicker = 0.35f; ff.animateFlameMesh = false;
            }
            PrefabUtility.SaveAsPrefabAsset(root, ResFolder + "/Prologue_Ship.prefab");
            Object.DestroyImmediate(root);
        }

        static Transform Find(Transform root, string part)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.Contains(part) && t.GetComponent<Renderer>() != null) return t;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.Contains(part)) return t;
            return null;
        }

        static Material DoubleSided(Material m) { if (m.HasProperty("_Cull")) { m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); } return m; }

        static void Rope(Transform parent, Vector3 a, Vector3 b, Material m)
        {
            var d = b - a; if (d.sqrMagnitude < 0.01f) return;
            Cyl(parent, "Rope", (a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d), new Vector3(0.035f, d.magnitude * 0.5f, 0.035f), m);
        }

        /// <summary>A cloth sheet hanging down from 'topCentre' (width w, height h), bulging forward (+Z) by 'billow'. torn = ragged bottom edge.</summary>
        static GameObject Sail(Transform parent, string name, Vector3 topCentre, float w, float h, float billow, bool torn, Material m)
        {
            const int NX = 10, NY = 8;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var rng = new System.Random(name.Length * 31);
            for (int y = 0; y <= NY; y++)
                for (int x = 0; x <= NX; x++)
                {
                    float u = x / (float)NX, t = y / (float)NY;
                    float bulge = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI * 0.9f) * billow;
                    float sag = torn && y == NY ? (float)rng.NextDouble() * h * 0.18f : 0f;
                    v.Add(new Vector3((u - 0.5f) * w * (1f - t * 0.08f), -t * h + sag, bulge));
                    uv.Add(new Vector2(u, 1f - t));
                }
            for (int y = 0; y < NY; y++)
                for (int x = 0; x < NX; x++)
                {
                    if (torn && y == NY - 1 && rng.NextDouble() < 0.3) continue;            // rips
                    int i = y * (NX + 1) + x;
                    tri.AddRange(new[] { i, i + 1, i + NX + 1, i + 1, i + NX + 2, i + NX + 1 });
                }
            var mesh = new Mesh { name = "Sail_" + name }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh = MadushaEditorUtil.SaveMeshAsset(mesh, $"{ResFolder}/Meshes/Ship_{name}.asset");
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = topCentre;
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            return g;
        }

        static void Jib(Transform parent, Vector3 top, Vector3 bowTip, Vector3 foot, Material m)
        {
            var mesh = new Mesh { name = "Sail_Jib" };
            mesh.vertices = new[] { top, bowTip, foot }; mesh.triangles = new[] { 0, 1, 2 };
            mesh.uv = new[] { new Vector2(0.5f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh = MadushaEditorUtil.SaveMeshAsset(mesh, $"{ResFolder}/Meshes/Ship_Jib.asset");
            var g = new GameObject("Jib"); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        // ================= invisible walls around the playable area =================
        /// <summary>Walks the ground from the spawn in 2 m steps; wherever the ground ends (water, a drop of more than 3.5 m,
        /// too steep, too far below the spawn, nothing there) an invisible wall is placed. Uses the "Ignore Raycast" layer so it never blocks
        /// interaction or the camera, only the player.</summary>
        static int AddBoundaries(Transform root, Scene scene, Vector3 spawn, float waterY, List<Vector3> interest)
        {
            const float C = 2f;
            var area = FindArea(scene, spawn, false); area.Expand(new Vector3(30f, 0f, 30f));
            int nx = Mathf.CeilToInt(area.size.x / C), nz = Mathf.CeilToInt(area.size.z / C);
            if (nx * nz > 250000) return 0;
            var h = new float[nx, nz]; var ok = new bool[nx, nz];
            float top = area.max.y + 60f;
            float seaLevel = float.IsNegativeInfinity(waterY) ? float.NegativeInfinity : waterY - 0.5f;   // FindWaterY adds 0.5 m; the beach sand is only just above the real sea level
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var p = new Vector3(area.min.x + (i + 0.5f) * C, top, area.min.z + (j + 0.5f) * C);
                    h[i, j] = float.NegativeInfinity;
                    if (!Physics.Raycast(p, Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider.name.StartsWith("Bound_")) continue;
                    h[i, j] = hit.point.y;
                    ok[i, j] = hit.normal.y > 0.5f && hit.point.y > seaLevel + 0.05f && hit.point.y > spawn.y - 20f && hit.point.y < spawn.y + 150f;
                }
            Vector2Int Cell(Vector3 w) => new Vector2Int(Mathf.Clamp(Mathf.FloorToInt((w.x - area.min.x) / C), 0, nx - 1), Mathf.Clamp(Mathf.FloorToInt((w.z - area.min.z) / C), 0, nz - 1));
            var start = Cell(spawn); ok[start.x, start.y] = true;
            if (float.IsNegativeInfinity(h[start.x, start.y])) h[start.x, start.y] = spawn.y - 1f;
            foreach (var q in interest) { var c = Cell(q); if (!float.IsNegativeInfinity(h[c.x, c.y])) ok[c.x, c.y] = true; }   // never wall off an item or exit

            bool Pass(int i, int j, int a, int b) => a >= 0 && b >= 0 && a < nx && b < nz && ok[a, b];
            var reach = new bool[nx, nz]; var queue = new Queue<Vector2Int>(); queue.Enqueue(start); reach[start.x, start.y] = true;
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in dirs)
                {
                    int a = c.x + d.x, b = c.y + d.y;
                    if (!Pass(c.x, c.y, a, b) || reach[a, b]) continue;
                    reach[a, b] = true; queue.Enqueue(new Vector2Int(a, b));
                }
            }

            int reachedCells = 0; foreach (var r in reach) if (r) reachedCells++;
            if (reachedCells < 400)                                          // under ~40x40 m: the ground test failed here - never box the player in
            { Debug.LogWarning($"[World] {scene.name}: playable area looked too small ({reachedCells} cells) - no invisible walls added."); return 0; }
            // only the OUTSIDE counts: cells that can't be reached but are connected to the edge of the map.
            // Holes in the middle (a generator, a crate, a rock) get no walls - they are solid anyway, and an invisible
            // wall around them would block pressing [E] on them.
            var outside = new bool[nx, nz]; var oq = new Queue<Vector2Int>();
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                if ((i == 0 || j == 0 || i == nx - 1 || j == nz - 1) && !reach[i, j]) { outside[i, j] = true; oq.Enqueue(new Vector2Int(i, j)); }
            while (oq.Count > 0)
            {
                var c = oq.Dequeue();
                foreach (var d in dirs)
                {
                    int a = c.x + d.x, b = c.y + d.y;
                    if (a < 0 || b < 0 || a >= nx || b >= nz || reach[a, b] || outside[a, b]) continue;
                    outside[a, b] = true; oq.Enqueue(new Vector2Int(a, b));
                }
            }
            var parent = new GameObject("PlayAreaBounds").transform; parent.SetParent(root, false);
            int walls = 0;
            // walls on the cell edges between a reachable cell and one that isn't; merged into long runs
            for (int pass = 0; pass < 4; pass++)
            {
                var d = dirs[pass];
                bool vertical = d.x != 0;                                    // edge runs along Z when the step is along X
                int outer = vertical ? nx : nz, inner = vertical ? nz : nx;
                for (int o = 0; o < outer; o++)
                {
                    int runStart = -1; float lo = float.MaxValue, hi = float.MinValue;
                    for (int k = 0; k <= inner; k++)
                    {
                        bool edge = false;
                        if (k < inner)
                        {
                            int i = vertical ? o : k, j = vertical ? k : o;
                            int a = i + d.x, b = j + d.y;
                            edge = reach[i, j] && (a < 0 || b < 0 || a >= nx || b >= nz || outside[a, b]);   // only where the walkable ground really ends
                            if (edge) { lo = Mathf.Min(lo, h[i, j]); hi = Mathf.Max(hi, h[i, j]); }
                        }
                        if (edge && runStart < 0) runStart = k;
                        if (!edge && runStart >= 0)
                        {
                            float len = (k - runStart) * C;
                            float along0 = (vertical ? area.min.z : area.min.x) + runStart * C;
                            float across = (vertical ? area.min.x : area.min.z) + (o + 0.5f) * C + (vertical ? d.x : d.y) * C * 0.5f;
                            var g = new GameObject("Wall") { layer = 2 }; g.transform.SetParent(parent, false);
                            var center = vertical ? new Vector3(across, (lo + hi) * 0.5f + 1.5f, along0 + len * 0.5f) : new Vector3(along0 + len * 0.5f, (lo + hi) * 0.5f + 1.5f, across);
                            g.transform.position = center;
                            var box = g.AddComponent<BoxCollider>();
                            float tall = hi - lo + 9f;
                            box.size = vertical ? new Vector3(0.4f, tall, len) : new Vector3(len, tall, 0.4f);
                            walls++;
                            runStart = -1; lo = float.MaxValue; hi = float.MinValue;
                        }
                    }
                }
            }
            Debug.Log($"[World] {scene.name}: {walls} invisible walls around the playable area.");
            return walls;
        }

        // ================= army camp tents you can walk into =================
        static int AddTents(Transform root, Scene scene, List<Vector3> interest)
        {
            var found = new List<Transform>();
            foreach (var go in scene.GetRootGameObjects())
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("MilitaryTent")) continue;
                    bool nested = false; for (var p = t.parent; p != null; p = p.parent) if (p.name.StartsWith("MilitaryTent")) nested = true;
                    if (!nested) found.Add(t);
                }
            if (found.Count == 0) return 0;
            var centre = Vector3.zero; foreach (var t in found) centre += Bounds(t.gameObject).center; centre /= found.Count;
            var parent = new GameObject("Tents").transform; parent.SetParent(root, false);
            var canvas = MadushaEditorUtil.Lit("Mat_Tent_Canvas", new Color(0.31f, 0.34f, 0.22f), 0.08f);
            var canvasDark = MadushaEditorUtil.Lit("Mat_Tent_CanvasInner", new Color(0.2f, 0.22f, 0.14f), 0.05f);
            var floor = MadushaEditorUtil.Lit("Mat_Tent_Floor", new Color(0.16f, 0.17f, 0.12f), 0.05f);
            var wood = MadushaEditorUtil.Lit("Mat_Tent_Wood", new Color(0.42f, 0.3f, 0.18f), 0.15f);
            var metal = MadushaEditorUtil.Lit("Mat_Tent_Metal", new Color(0.26f, 0.28f, 0.24f), 0.35f);
            var olive = MadushaEditorUtil.Lit("Mat_Tent_Crate", new Color(0.28f, 0.31f, 0.18f), 0.2f);
            var cloth = MadushaEditorUtil.Lit("Mat_Tent_Bedroll", new Color(0.36f, 0.3f, 0.22f), 0.05f);
            var rope = MadushaEditorUtil.Lit("Mat_Tent_Rope", new Color(0.55f, 0.48f, 0.34f), 0.05f);
            var glow = MadushaEditorUtil.UnlitGlow("Mat_Tent_LampGlow", new Color(3f, 2.1f, 0.9f));
            var gable = GableMesh();
            int n = 0, k = 0;
            foreach (var t in found)
            {
                var b = Bounds(t.gameObject);
                // long side of the original tent
                var fwd = t.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                var right = Vector3.Cross(Vector3.up, fwd);
                float sizeF = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(fwd.x), 0f, Mathf.Abs(fwd.z))));
                float sizeR = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(right.x), 0f, Mathf.Abs(right.z))));
                var along = sizeF >= sizeR ? fwd : right;                     // ridge direction
                float L = Mathf.Max(Mathf.Max(sizeF, sizeR), 5f), W = Mathf.Clamp(Mathf.Min(sizeF, sizeR), 4.2f, 6f), H = Mathf.Max(b.size.y, 2.9f);
                // the open end faces the middle of the camp
                var toMid = centre - b.center; toMid.y = 0f;
                if (Vector3.Dot(toMid, along) < 0f) along = -along;
                float groundY = b.min.y;
                if (Physics.Raycast(b.center + Vector3.up * 20f, Vector3.down, out var g, 60f, ~0, QueryTriggerInteraction.Ignore) && !g.collider.transform.IsChildOf(t)) groundY = g.point.y;

                var tent = new GameObject("Tent_" + (k++)).transform; tent.SetParent(parent, false);
                tent.SetPositionAndRotation(new Vector3(b.center.x, groundY, b.center.z), Quaternion.LookRotation(along));
                tent.gameObject.AddComponent<HideOriginal>().targetPath = PathOf(t);

                float a = Mathf.Atan2(H, W * 0.5f) * Mathf.Rad2Deg, slant = Mathf.Sqrt(W * W * 0.25f + H * H);
                Box(tent, "RoofR", new Vector3(W * 0.25f, H * 0.5f, 0f), Quaternion.Euler(0f, 0f, -a), new Vector3(slant + 0.15f, 0.06f, L), canvas, true);
                Box(tent, "RoofL", new Vector3(-W * 0.25f, H * 0.5f, 0f), Quaternion.Euler(0f, 0f, a), new Vector3(slant + 0.15f, 0.06f, L), canvas, true);
                Box(tent, "InnerR", new Vector3(W * 0.25f - 0.05f, H * 0.5f, 0f), Quaternion.Euler(0f, 0f, -a), new Vector3(slant, 0.02f, L - 0.05f), canvasDark, false);
                Box(tent, "InnerL", new Vector3(-W * 0.25f + 0.05f, H * 0.5f, 0f), Quaternion.Euler(0f, 0f, a), new Vector3(slant, 0.02f, L - 0.05f), canvasDark, false);
                var back = new GameObject("BackWall"); back.transform.SetParent(tent, false);
                back.transform.localPosition = new Vector3(0f, 0f, -L * 0.5f); back.transform.localScale = new Vector3(W, H, 1f);
                back.AddComponent<MeshFilter>().sharedMesh = gable; back.AddComponent<MeshRenderer>().sharedMaterial = canvas;
                var bc = back.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.5f, 0f); bc.size = new Vector3(1f, 1f, 0.05f);
                Box(tent, "Floor", new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(W - 0.5f, 0.03f, L - 0.3f), floor, false);
                // poles, ridge, rolled-up door flaps, guy ropes
                Cyl(tent, "Ridge", new Vector3(0f, H, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.07f, L * 0.5f + 0.1f, 0.07f), wood);
                Cyl(tent, "PoleF", new Vector3(0f, H * 0.5f, L * 0.5f - 0.1f), Quaternion.identity, new Vector3(0.08f, H * 0.5f, 0.08f), wood);
                Cyl(tent, "PoleB", new Vector3(0f, H * 0.5f, -L * 0.5f + 0.1f), Quaternion.identity, new Vector3(0.08f, H * 0.5f, 0.08f), wood);
                foreach (var side in new[] { -1f, 1f })
                {
                    Cyl(tent, "Flap", new Vector3(side * W * 0.25f, H * 0.5f, L * 0.5f + 0.05f), Quaternion.Euler(0f, 0f, side * (90f - a)), new Vector3(0.22f, slant * 0.5f, 0.22f), canvas);
                    foreach (var z in new[] { -L * 0.35f, L * 0.35f })
                    {
                        var from = new Vector3(side * W * 0.5f, 0.15f, z); var to = new Vector3(side * (W * 0.5f + 1.3f), 0f, z);
                        var mid = (from + to) * 0.5f; var dir = to - from;
                        Cyl(tent, "Rope", mid, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(0.02f, dir.magnitude * 0.5f, 0.02f), rope);
                        Box(tent, "Stake", to, Quaternion.identity, new Vector3(0.06f, 0.25f, 0.06f), wood, false);
                    }
                }
                // inside (only if the team didn't already put something there)
                bool busy = false; var inner = new Bounds(b.center, new Vector3(b.size.x, 6f, b.size.z));
                foreach (var q in interest) if (inner.Contains(q)) busy = true;
                if (!busy)
                {
                    float x = W * 0.5f - 0.95f;
                    // cot
                    Box(tent, "CotBed", new Vector3(x, 0.42f, -0.4f), Quaternion.identity, new Vector3(0.75f, 0.08f, 1.9f), cloth, true);
                    Box(tent, "CotFrame", new Vector3(x, 0.36f, -0.4f), Quaternion.identity, new Vector3(0.8f, 0.05f, 1.95f), metal, false);
                    foreach (var lx in new[] { -0.35f, 0.35f }) foreach (var lz in new[] { -1.3f, 0.5f })
                        Box(tent, "CotLeg", new Vector3(x + lx, 0.17f, lz), Quaternion.identity, new Vector3(0.04f, 0.34f, 0.04f), metal, false);
                    Box(tent, "Pillow", new Vector3(x, 0.5f, -1.15f), Quaternion.identity, new Vector3(0.5f, 0.1f, 0.3f), cloth, false);
                    // crates + table with a lamp on the other side
                    Box(tent, "Crate", new Vector3(-x, 0.25f, -L * 0.5f + 0.7f), Quaternion.Euler(0f, 8f, 0f), new Vector3(0.9f, 0.5f, 0.6f), olive, true);
                    Box(tent, "Crate2", new Vector3(-x + 0.05f, 0.67f, -L * 0.5f + 0.72f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.6f, 0.34f, 0.45f), olive, true);
                    Box(tent, "Table", new Vector3(-x, 0.74f, 0.4f), Quaternion.identity, new Vector3(0.7f, 0.05f, 1.1f), wood, true);
                    foreach (var lx in new[] { -0.3f, 0.3f }) foreach (var lz in new[] { -0.45f, 0.45f })
                        Box(tent, "TableLeg", new Vector3(-x + lx, 0.36f, 0.4f + lz), Quaternion.identity, new Vector3(0.05f, 0.72f, 0.05f), wood, false);
                    Box(tent, "Lamp", new Vector3(-x, 0.86f, 0.55f), Quaternion.identity, new Vector3(0.12f, 0.18f, 0.12f), glow, false);
                    var lamp = new GameObject("LampLight"); lamp.transform.SetParent(tent, false); lamp.transform.localPosition = new Vector3(-x, 1.2f, 0.55f);
                    var l = lamp.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.4f); l.range = 4.5f; l.intensity = 1.4f; l.shadows = LightShadows.None;
                    Box(tent, "Map", new Vector3(-x, 0.775f, 0.25f), Quaternion.Euler(0f, 12f, 0f), new Vector3(0.45f, 0.005f, 0.35f), cloth, false);
                }
                n++;
            }
            Debug.Log($"[World] ArmyCamp: {n} tents replaced with walk-in tents.");
            return n;
        }

        static void Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material m, bool collide)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            if (!collide) Object.DestroyImmediate(g.GetComponent<Collider>());
        }

        static void Cyl(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(g.GetComponent<Collider>());
        }

        static Mesh GableMesh()
        {
            string path = ResFolder + "/Meshes/Tent_Gable.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            var m = new Mesh { name = "Tent_Gable" };
            m.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, 1f, 0f) };
            m.triangles = new[] { 0, 2, 1, 3, 4, 5 };                         // both sides
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.forward, Vector3.forward, Vector3.forward };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1) };
            m.RecalculateBounds();
            return MadushaEditorUtil.SaveMeshAsset(m, path);
        }

        // ================= sea: deep moving water + foam where the waves meet the sand =================
        static int AddSea(Transform root, Scene scene, float waterY, Vector3 spawn)
        {
            int n = 0;
            var parent = new GameObject("Sea").transform; parent.SetParent(root, false);
            var sea = SeaMaterial();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.hideFlags != HideFlags.None || go.name.StartsWith("MadushaDressing")) continue;
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    string mat = mr.sharedMaterial != null ? mr.sharedMaterial.name.ToLowerInvariant() : "";
                    string nm = mr.name.ToLowerInvariant();
                    if (!(Has(nm, "ocean", "sea") || Has(mat, "ocean", "sea", "water"))) continue;
                    if (Mathf.Max(mr.bounds.size.x, mr.bounds.size.z) < 30f) continue;
                    Mesh mesh;
                    try { mesh = SkinMesh(mf.sharedMesh, mf.transform); } catch { continue; }
                    mesh = MadushaEditorUtil.SaveMeshAsset(mesh, $"{ResFolder}/Meshes/{scene.name}_Sea_{n}_{Safe(mr.name)}.asset");
                    var g = new GameObject("Sea_" + mr.name); g.transform.SetParent(parent, false);
                    g.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); g.transform.localScale = mf.transform.lossyScale;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = sea; r.shadowCastingMode = ShadowCastingMode.Off;
                    var w = g.AddComponent<LiveWater>();
                    w.ripplesPerMetre = 0.045f; w.flow = new Vector2(0.012f, 0.007f); w.calmBump = 0.4f; w.rainBump = 0.7f; w.smoothness = 0.62f;
                    w.useTint = true; w.tint = new Color(0.05f, 0.27f, 0.32f, 0.9f); w.noSkyReflection = true;
                    g.AddComponent<GroundSkin>().targetPath = PathOf(mr.transform);
                    n++;
                }
            }
            // (shore foam switched off: the particle shader gave coloured artefacts)
            if (parent.childCount == 0) Object.DestroyImmediate(parent.gameObject);
            return n;
        }

        /// <summary>Raycast down that ignores water surfaces.</summary>
        static bool GroundHit(Vector3 from, out RaycastHit best)
        {
            best = default; float d = float.MaxValue; bool any = false;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 900f, ~0, QueryTriggerInteraction.Ignore))
            {
                var r = h.collider.GetComponent<Renderer>();
                string n = (h.collider.name + " " + (r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
                if (Has(n, "ocean", "water", "sea")) continue;
                if (h.distance < d) { d = h.distance; best = h; any = true; }
            }
            return any;
        }

        static Material SeaMaterial()
        {
            const string path = GroundMatFolder + "/Mat_Sea.mat";
            MadushaEditorUtil.EnsureFolder(GroundMatFolder);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Mat_Sea" }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.05f, 0.27f, 0.32f, 0.9f));
            m.SetFloat("_Smoothness", 0.62f); m.SetFloat("_Metallic", 0f);
            // transparent so the sand shows through at the shore
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>White foam strips where the water line touches the ground (found with raycasts), animated by ShoreFoam.</summary>
        static int AddFoam(Transform parent, Scene scene, float realWaterY, Vector3 spawn)
        {
            float waterY = realWaterY;
            var area = FindArea(scene, spawn, false); area.Expand(new Vector3(60f, 0f, 60f));
            const float C = 1.5f;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            for (float x = area.min.x; x < area.max.x; x += C)
                for (float z = area.min.z; z < area.max.z; z += C)
                {
                    if (!GroundHit(new Vector3(x, area.max.y + 60f, z), out var hit)) continue;
                    float dy = hit.point.y - waterY;
                    if (dy < -0.9f || dy > 0.35f) continue;                    // only the strip where the shore meets the water
                    float a = 1f - Mathf.Clamp01(Mathf.Abs(dy + 0.25f) / 0.65f);
                    int i0 = verts.Count; float s = C * 0.75f;
                    var c = new Vector3(x, waterY + 0.04f, z);
                    verts.Add(c + new Vector3(-s, 0, -s)); verts.Add(c + new Vector3(s, 0, -s)); verts.Add(c + new Vector3(s, 0, s)); verts.Add(c + new Vector3(-s, 0, s));
                    uvs.Add(new Vector2(x, z) * 0.12f); uvs.Add(new Vector2(x + 2 * s, z) * 0.12f); uvs.Add(new Vector2(x + 2 * s, z + 2 * s) * 0.12f); uvs.Add(new Vector2(x, z + 2 * s) * 0.12f);
                    for (int q = 0; q < 4; q++) cols.Add(new Color(1f, 1f, 1f, a));
                    tris.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
                    if (verts.Count > 60000) break;
                }
            if (verts.Count == 0) return 0;
            var mesh = new Mesh { name = scene.name + "_Foam", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh = MadushaEditorUtil.SaveMeshAsset(mesh, $"{ResFolder}/Meshes/{scene.name}_Foam.asset");
            var g = new GameObject("ShoreFoam"); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = FoamMaterial(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            g.AddComponent<ShoreFoam>();
            return 1;
        }

        static Material FoamMaterial()
        {
            const string path = GroundMatFolder + "/Mat_ShoreFoam.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = MadushaEditorUtil.ParticleMaterial();
                if (src == null) return null;
                m = new Material(src) { name = "Mat_ShoreFoam" };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", FoamTexture()); m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.8f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D FoamTexture()
        {
            const string path = "Assets/Madusha/Textures/T_ShoreFoam.png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t != null) return t;
            MadushaEditorUtil.EnsureFolder("Assets/Madusha/Textures");
            const int N = 256; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); var rng = new System.Random(2);
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float f = Mathf.Sin((u * 3f + Mathf.Sin(v * 6.283f * 2f) * 0.3f) * 6.283f * 2f) * 0.5f + 0.5f;
                    f *= Mathf.Sin((v * 2f + Mathf.Sin(u * 6.283f) * 0.4f) * 6.283f * 3f) * 0.5f + 0.5f;
                    f = Mathf.Clamp01(Mathf.Pow(f, 0.6f) * 1.2f - (float)rng.NextDouble() * 0.25f);
                    px[y * N + x] = new Color(1f, 1f, 1f, f);
                }
            tex.SetPixels(px); tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null) { imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------- helpers ----------
        static Dictionary<Kind, List<GameObject>> LoadSets() => new()
        {
            { Kind.Grass, Load(Grass) }, { Kind.Plant, Load(Plants) }, { Kind.Bush, Load(Bushes) }, { Kind.Tree, Load(Trees) },
            { Kind.Detail, Load(Details) }, { Kind.Rock, Load(Rocks) }, { Kind.Tree + 100, Load(Palms) }, { Kind.Detail + 100, Load(Driftwood) },
        };

        static List<GameObject> Load(string[] names)
        {
            var list = new List<GameObject>();
            var folders = Array.FindAll(Packs, AssetDatabase.IsValidFolder);
            foreach (var n in names)
                foreach (var guid in AssetDatabase.FindAssets(n + " t:Prefab", folders))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetFileNameWithoutExtension(path) != n) continue;
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go != null) { list.Add(go); break; }
                }
            return list;
        }

        static SceneLookProfile.MaterialTint Tint(string n, Color c) => new SceneLookProfile.MaterialTint { materialName = n, color = c };

        const int ProfileVersion = 4;
        // what the player remembers after waking up (only at the start of the game, on the beach)
        static readonly Dictionary<string, string> Memories = new()
        {
            { "Beach", "The storm...\nThe waves lifting the ship...\nThe rocks... the hull splitting apart...\nThen nothing." },
        };
        static void Profile(string scene, ArrivalStyle arrival, string title, string sub, string step, SceneLookProfile.MaterialTint[] tints,
                            Color filter, Color shadows, Color highlights, float saturation, float rain = 0f)
        {
            string path = ResFolder + "/" + scene + "_Look.asset";
            var p = AssetDatabase.LoadAssetAtPath<SceneLookProfile>(path);
            bool isNew = p == null;
            if (!isNew && p.version >= ProfileVersion) return;                 // never overwrite your own tweaks
            Memories.TryGetValue(scene, out var memory);
            if (!isNew)                                                         // older profile: only update the story parts + weather + menu grade
            {
                p.arrival = arrival; p.memory = memory ?? ""; p.rain = rain;
                if (scene == "MainMenu") MenuGrade(p, filter, shadows, highlights, saturation);
                if (scene == "TowerSite") { p.colorFilter = filter; p.saturation = saturation; }
                p.version = ProfileVersion; EditorUtility.SetDirty(p); return;
            }
            p = ScriptableObject.CreateInstance<SceneLookProfile>();
            p.memory = memory ?? ""; p.rain = rain;
            p.arrival = arrival; p.title = title; p.subtitle = sub; p.footstep = step;
            p.tints.Clear(); if (tints != null) p.tints.AddRange(tints);
            p.cinematic = true; p.colorFilter = filter; p.shadowTint = shadows; p.highlightTint = highlights; p.saturation = saturation;
            if (scene == "MainMenu") MenuGrade(p, filter, shadows, highlights, saturation);
            p.version = ProfileVersion;
            AssetDatabase.CreateAsset(p, path);
        }

        // the title screen: warm, dim, filmic dusk
        static void MenuGrade(SceneLookProfile p, Color filter, Color shadows, Color highlights, float saturation)
        {
            p.colorFilter = filter; p.shadowTint = shadows; p.highlightTint = highlights; p.saturation = saturation;
            p.exposure = -0.45f; p.contrast = 18f; p.vignette = 0.42f; p.grain = 0.3f; p.bloom = 0.8f;
        }

        static bool Has(string s, params string[] keys) { foreach (var k in keys) if (s.Contains(k)) return true; return false; }
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a; float t = ab.sqrMagnitude < 0.001f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }
    }
}
