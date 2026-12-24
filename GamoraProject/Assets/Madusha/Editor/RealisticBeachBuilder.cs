using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Gamora.Madusha;
using Object = UnityEngine.Object;

namespace Gamora.Editor
{
    /// <summary>
    /// Gamora > Madusha > World > 5. Build Realistic Beach
    /// Sets up the new ship, sea, sand, sky and plants: texture settings, materials, prefabs and the shoreline map.
    /// Writes only inside Assets/Madusha. Safe to run again after changing a model or texture.
    /// </summary>
    public static class RealisticBeachBuilder
    {
        const string Root = "Assets/Madusha/", Res = Root + "Resources/MadushaWorld", Tex = Root + "Textures/Nature/", ShipTex = Root + "Models/Ship/Textures/", Mat = Root + "Materials/Realistic", ShipModels = Root + "Models/Ship/", Nature = Root + "Models/Nature/", Prefabs = Root + "Prefabs/Realistic";

        [MenuItem("Gamora/Madusha/World/5. Build Realistic Beach", priority = 5)]
        public static void BuildMenu() { Build(); EditorUtility.DisplayDialog("Realistic beach", "Done. Press Play in the Beach scene to see it.\nThe team's scene file was not changed.", "OK"); }

        public static void Build()
        {
            MadushaEditorUtil.EnsureFolder(Mat); MadushaEditorUtil.EnsureFolder(Prefabs); MadushaEditorUtil.EnsureFolder(Res);
            Textures(); Models(); AssetDatabase.Refresh();

            string path = Res + "/BeachRealism.asset"; var set = AssetDatabase.LoadAssetAtPath<BeachRealismSet>(path);
            if (set == null) { set = ScriptableObject.CreateInstance<BeachRealismSet>(); AssetDatabase.CreateAsset(set, path); }

            // ---------- materials
            var hull = Lit("Mat_Ship_Hull", ShipTex + "Ship_Hull_BaseColor.jpg", ShipTex + "Ship_Hull_Normal.jpg", ShipTex + "Ship_Hull_MetallicSmoothness.png", ShipTex + "Ship_Hull_AO.png");
            var fit = Lit("Mat_Ship_Fittings", ShipTex + "Ship_Fittings_BaseColor.png", ShipTex + "Ship_Fittings_Normal.png", ShipTex + "Ship_Fittings_MetallicSmoothness.png", null);
            var sails = Leaf("Mat_Ship_Canvas", ShipTex + "Ship_Sails_BaseColor.png", ShipTex + "Ship_Sails_Normal.png", 0.5f, 0.45f, 0.06f, 0.05f, new Color(1f, 0.93f, 0.8f));
            var glow = MadushaEditorUtil.UnlitGlow("Mat_Ship_WarmGlow", new Color(2.9f, 0.92f, 0.20f));
            var mask = Plain("Mat_Ship_WaterMask", "Gamora/Water Mask");
            var palmBark = Leaf("Mat_PalmBark", Tex + "PalmBark_BaseColor.png", Tex + "PalmBark_Normal.png", 0f, 0f, 0.12f, 1f, Color.white);
            var palmLeaf = Leaf("Mat_PalmFrond", Tex + "PalmFrond_BaseColor.png", null, 0.38f, 0.95f, 0.34f, 1f, new Color(1.05f, 1.15f, 0.45f));
            var treeBark = Leaf("Mat_TreeBark", Tex + "TreeBark_BaseColor.png", Tex + "TreeBark_Normal.png", 0f, 0f, 0.1f, 1f, Color.white);
            var foliage = Leaf("Mat_Foliage", Tex + "Foliage_BaseColor.png", null, 0.38f, 0.85f, 0.26f, 1f, new Color(1.05f, 1.15f, 0.45f));
            var rock = Lit("Mat_Rock_Real", Tex + "Rock_BaseColor.png", Tex + "Rock_Normal.png", null, null); rock.SetFloat("_Smoothness", 0.2f); rock.SetTextureScale("_BaseMap", Vector2.one * 0.9f); rock.enableInstancing = true;

            set.sea = Plain("Mat_RealisticSea", "Gamora/Realistic Sea");
            set.sea.SetTexture("_NormalA", T(Tex + "Water_NormalA.png")); set.sea.SetTexture("_NormalB", T(Tex + "Water_NormalB.png")); set.sea.SetTexture("_Foam", T(Tex + "Water_Foam.png"));
            set.sky = Plain("Mat_RealisticSky", "Gamora/Sky");
            set.ground = Plain("Mat_BeachGround", "Gamora/Beach Ground"); Ground(set.ground);
            set.mountain = Plain("Mat_FarIsland", "Gamora/Beach Ground"); Ground(set.mountain); set.mountain.SetFloat("_Mountain", 1f);
            set.spray = SprayMaterial(); set.noise = T(Tex + "Noise_Tile.png");

            var map = new Dictionary<string, Material>
            {
                { "Ship_Hull", hull }, { "Ship_Fittings", fit }, { "Ship_Sails", sails }, { "Ship_LanternGlow", glow }, { "Ship_WaterMask", mask },
                { "Nature_PalmBark", palmBark }, { "Nature_PalmFrond", palmLeaf }, { "Nature_TreeBark", treeBark }, { "Nature_Foliage", foliage }, { "Nature_Rock", rock }
            };

            Terrain(set);
            set.nature = NaturePrefab(map, treeBark, foliage, rock);
            set.floatingProps = Props(map);
            set.wreck = WreckPrefab(map, set.floatingProps, set);
            set.stormShip = ShipPrefab(map);
            set.stormReef = ReefPrefab(rock);
            EditorUtility.SetDirty(set); AssetDatabase.SaveAssets();
            string report = $"[Realistic beach] built. Sea and sky: {set.Complete}, plants: {set.NatureReady}, shipwreck: {set.WreckReady}, storm ship: {set.StormReady}";
            if (set.Complete && set.NatureReady && set.WreckReady && set.StormReady) Debug.Log(report); else Debug.LogError(report + " - the parts that say False will use the original look.");
        }

        // ================= import settings =================
        static void Textures()
        {
            foreach (var dir in new[] { Tex, ShipTex })
                foreach (var f in Directory.GetFiles(dir))
                {
                    if (f.EndsWith(".meta")) continue; var p = f.Replace('\\', '/'); var n = Path.GetFileNameWithoutExtension(p);
                    if (AssetImporter.GetAtPath(p) is not TextureImporter i) continue;
                    bool normal = n.Contains("Normal"), linear = normal || n.Contains("MetallicSmoothness") || n.EndsWith("_AO") || n.StartsWith("Water_Foam") || n.StartsWith("Noise_"), cut = n is "PalmFrond_BaseColor" or "Foliage_BaseColor" or "Ship_Sails_BaseColor" or "Spray_Puff";
                    i.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; i.sRGBTexture = !linear; i.mipmapEnabled = true; i.wrapMode = n.StartsWith("Ship_") || cut ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    i.anisoLevel = 6; i.filterMode = FilterMode.Trilinear; i.maxTextureSize = n.StartsWith("Ship_Hull_") && !n.Contains("Metallic") ? 4096 : 2048; i.isReadable = n == "Noise_Tile"; i.streamingMipmaps = false;
                    i.alphaIsTransparency = cut; i.mipMapsPreserveCoverage = cut && n != "Spray_Puff"; if (cut) i.alphaTestReferenceValue = 0.4f;
                    i.textureCompression = n == "Noise_Tile" ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                    i.SaveAndReimport();
                }
        }

        static void Models()
        {
            foreach (var p in new[] { ShipModels + "Ship_Storm.fbx", ShipModels + "Ship_Wreck.fbx", ShipModels + "Ship_Props.fbx", Nature + "Beach_Palms.fbx", Nature + "Nature_Kit.fbx" })
            {
                if (AssetImporter.GetAtPath(p) is not ModelImporter i) { Debug.LogError("[Realistic beach] missing model " + p); continue; }
                i.importCameras = false; i.importLights = false; i.importAnimation = false; i.animationType = ModelImporterAnimationType.None; i.isReadable = true; i.meshCompression = ModelImporterMeshCompression.Off;
                i.importNormals = ModelImporterNormals.Import; i.importTangents = ModelImporterTangents.CalculateMikk; i.addCollider = false; i.SaveAndReimport();
            }
        }

        // ================= materials =================
        static Texture2D T(string p) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p); if (t == null) Debug.LogError("[Realistic beach] missing texture " + p); return t; }
        static Material Plain(string name, string shader)
        {
            var sh = Shader.Find(shader); if (sh == null) { Debug.LogError("[Realistic beach] missing shader " + shader); sh = Shader.Find("Universal Render Pipeline/Lit"); }
            string p = $"{Mat}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); } else m.shader = sh;
            EditorUtility.SetDirty(m); return m;
        }
        static Material Lit(string name, string col, string nrm, string metal, string ao)
        {
            var m = Plain(name, "Universal Render Pipeline/Lit"); m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", T(col));
            m.SetTexture("_BumpMap", T(nrm)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 1f);
            if (metal != null) { m.SetTexture("_MetallicGlossMap", T(metal)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            if (ao != null) { m.SetTexture("_OcclusionMap", T(ao)); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", 1f); }
            return m;
        }
        static Material Leaf(string name, string col, string nrm, float cutoff, float through, float smooth, float wind, Color sun)
        {
            var m = Plain(name, "Gamora/Foliage"); m.SetTexture("_BaseMap", T(col)); m.SetFloat("_Cutoff", cutoff > 0f ? cutoff : -0.01f); m.SetFloat("_Translucency", through); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Wind", wind); m.SetColor("_ThroughTint", sun);
            if (nrm != null) { m.SetTexture("_BumpMap", T(nrm)); m.SetFloat("_Normal", 1f); } else m.SetFloat("_Normal", 0f);
            return m;
        }
        static void Ground(Material m)
        {
            m.SetTexture("_SandMap", T(Tex + "Sand_BaseColor.png")); m.SetTexture("_SandNormal", T(Tex + "Sand_Normal.png")); m.SetTexture("_RockMap", T(Tex + "Rock_BaseColor.png")); m.SetTexture("_RockNormal", T(Tex + "Rock_Normal.png"));
            m.SetTexture("_ForestMap", T(Tex + "Forest_BaseColor.png")); m.SetTexture("_ForestNormal", T(Tex + "Forest_Normal.png")); m.SetTexture("_FoamMap", T(Tex + "Water_Foam.png")); m.SetColor("_SandTint", new Color(1.07f, 1.065f, 1.09f));
        }
        static Material SprayMaterial()
        {
            string p = Mat + "/Mat_SeaSpray.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { var src = MadushaEditorUtil.ParticleMaterial(); m = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); m.name = "Mat_SeaSpray"; AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", T(Tex + "Spray_Puff.png")); m.SetColor("_BaseColor", new Color(0.50f, 0.57f, 0.64f, 1f)); EditorUtility.SetDirty(m); return m;
        }

        // ================= ground mesh and shoreline map =================
        static void Terrain(BeachRealismSet set)
        {
            var dressing = AssetDatabase.LoadAssetAtPath<GameObject>(Res + "/Beach_Dressing.prefab"); GroundSkin skin = null;
            if (dressing != null) foreach (var s in dressing.GetComponentsInChildren<GroundSkin>(true)) if (s.targetPath.EndsWith("BeachTerrain", StringComparison.Ordinal)) skin = s;
            if (skin == null) { Debug.LogError("[Realistic beach] no ground skin for BeachTerrain - run '2. Build Dressing' first."); return; }
            var src = skin.GetComponent<MeshFilter>().sharedMesh; var m4 = skin.transform.localToWorldMatrix; var v = src.vertices;

            // weld the split triangles so the ground is smooth
            var index = new Dictionary<Vector3Int, int>(); var pos = new List<Vector3>(); var remap = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var w = m4.MultiplyPoint3x4(v[i]); var k = new Vector3Int(Mathf.RoundToInt(w.x * 200f), Mathf.RoundToInt(w.y * 200f), Mathf.RoundToInt(w.z * 200f));
                if (!index.TryGetValue(k, out int id)) { id = pos.Count; index[k] = id; pos.Add(v[i]); }
                remap[i] = id;
            }
            var tri = new List<int>(); for (int s = 0; s < src.subMeshCount; s++) foreach (var i in src.GetTriangles(s)) tri.Add(remap[i]);
            var mesh = new Mesh { name = "Beach_SmoothGround", indexFormat = IndexFormat.UInt32 }; mesh.SetVertices(pos); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            set.terrainMesh = MadushaEditorUtil.SaveMeshAsset(mesh, Res + "/Meshes/Beach_SmoothGround.asset");

            // height of the ground around the sea level, and the distance to the shoreline
            const int N = 256; var world = new Vector3[pos.Count]; var lo = Vector2.one * float.MaxValue; var hi = Vector2.one * float.MinValue;
            for (int i = 0; i < world.Length; i++) { world[i] = m4.MultiplyPoint3x4(pos[i]); lo = Vector2.Min(lo, new Vector2(world[i].x, world[i].z)); hi = Vector2.Max(hi, new Vector2(world[i].x, world[i].z)); }
            var size = hi - lo; var h = new float[N * N]; for (int i = 0; i < h.Length; i++) h[i] = -12f;
            for (int t = 0; t < tri.Count; t += 3)
            {
                Vector3 a = world[tri[t]], b = world[tri[t + 1]], c = world[tri[t + 2]]; Vector2 G(Vector3 q) => new((q.x - lo.x) / size.x * N - 0.5f, (q.z - lo.y) / size.y * N - 0.5f);
                Vector2 A = G(a), B = G(b), C = G(c); float area = (B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y); if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x)))), y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float u = ((B.x - x) * (C.y - y) - (C.x - x) * (B.y - y)) / area, w = ((C.x - x) * (A.y - y) - (A.x - x) * (C.y - y)) / area, q = 1f - u - w;
                    if (u < -0.01f || w < -0.01f || q < -0.01f) continue; h[y * N + x] = Mathf.Max(h[y * N + x], a.y * u + b.y * w + c.y * q - set.seaLevel);
                }
            }
            var px = new Color[N * N]; float cell = size.x / N; const int R = 22;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                bool wet = h[y * N + x] < 0f; float best = R * R;
                for (int j = Mathf.Max(0, y - R); j <= Mathf.Min(N - 1, y + R); j++) for (int i = Mathf.Max(0, x - R); i <= Mathf.Min(N - 1, x + R); i++)
                    if ((h[j * N + i] < 0f) != wet) best = Mathf.Min(best, (i - x) * (i - x) + (j - y) * (j - y));
                px[y * N + x] = new Color(h[y * N + x], (Mathf.Sqrt(best) - 0.5f) * cell * (wet ? 1f : -1f), 0f, 1f);
            }
            for (int pass = 0; pass < 2; pass++)                                   // soften the distance a little: rounder wave lines
            {
                var o = (Color[])px.Clone();
                for (int y = 1; y < N - 1; y++) for (int x = 1; x < N - 1; x++) { float s = 0f; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) s += o[(y + j) * N + x + i].g; px[y * N + x].g = s / 9f; }
            }
            string p = Res + "/Beach_ShoreMap.asset"; AssetDatabase.DeleteAsset(p);
            var tex = new Texture2D(N, N, TextureFormat.RGHalf, false, true) { name = "Beach_ShoreMap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; tex.SetPixels(px); tex.Apply(false, false); AssetDatabase.CreateAsset(tex, p);
            set.shoreMap = tex; set.shoreRect = new Vector4(lo.x, lo.y, 1f / size.x, 1f / size.y);
        }

        // ================= prefabs =================
        static void Dress(GameObject go, Dictionary<string, Material> map)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var a = r.sharedMaterials;
                for (int i = 0; i < a.Length; i++) { if (a[i] == null) continue; foreach (var kv in map) if (a[i].name.StartsWith(kv.Key, StringComparison.Ordinal)) { a[i] = kv.Value; break; } }
                r.sharedMaterials = a;
            }
        }
        static GameObject Model(string path, Transform parent)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (src == null) { Debug.LogError("[Realistic beach] missing " + path); return new GameObject("missing"); }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, parent); PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); return g;
        }
        static GameObject Save(GameObject go, string name) { var p = PrefabUtility.SaveAsPrefabAsset(go, $"{Prefabs}/{name}.prefab"); Object.DestroyImmediate(go); return p; }

        [Serializable] class Layout { public Item[] items; }
        [Serializable] class Item { public string k; public float x, y, z, yaw, sx, sy, sz; }

        static GameObject NaturePrefab(Dictionary<string, Material> map, Material bark, Material leaves, Material rock)
        {
            var root = new GameObject("Beach_Nature"); var palms = Model(Nature + "Beach_Palms.fbx", root.transform); palms.name = "Palms"; Dress(palms, map);
            var f = new GameObject("Field"); f.transform.SetParent(root.transform, false); var field = f.AddComponent<NatureField>();
            string[] names = { "Tree_A", "Tree_B", "Tree_C", "Tree_D", "Bush_A", "Bush_B", "Fern_A", "Fern_B", "BigLeaf_A", "Rock_A", "Rock_B", "Rock_C", "Pebble_A", "Pebble_B" };
            field.firstPlant = 4; field.firstRock = 9; field.bark = bark; field.leaves = leaves; field.rock = rock; field.meshes = new Mesh[names.Length];
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Nature + "Nature_Kit.fbx")) if (o is Mesh m) { int i = Array.IndexOf(names, m.name); if (i >= 0) field.meshes[i] = m; }
            for (int i = 0; i < names.Length; i++) if (field.meshes[i] == null) Debug.LogError("[Realistic beach] missing mesh " + names[i]);
            var lay = JsonUtility.FromJson<Layout>(File.ReadAllText(Nature + "Beach_Layout.json")); var list = new List<NatureItem>();
            foreach (var it in lay.items) list.Add(new NatureItem { mesh = Array.IndexOf(names, it.k), position = new Vector3(it.x, it.y, it.z), yaw = it.yaw, scale = new Vector3(it.sx, it.sy, it.sz) });
            field.items = list.ToArray(); return Save(root, "Beach_Nature");
        }

        static GameObject[] Props(Dictionary<string, Material> map)
        {
            var all = Model(ShipModels + "Ship_Props.fbx", null); Dress(all, map); var list = new List<GameObject>();
            (string n, float kg, float up)[] kinds = { ("Prop_Barrel", 34f, 1.9f), ("Prop_Crate", 42f, 1.55f), ("Prop_CrateSmall", 24f, 1.6f), ("Prop_PlankLong", 11f, 1.8f), ("Prop_PlankShort", 6f, 1.8f) };
            foreach (var k in kinds)
            {
                Transform src = null; foreach (var t in all.GetComponentsInChildren<Transform>(true)) if (t.name == k.n) src = t;
                if (src == null) { Debug.LogError("[Realistic beach] missing " + k.n); continue; }
                var g = new GameObject(k.n); var vis = Object.Instantiate(src.gameObject, g.transform); vis.name = "Model"; vis.transform.localPosition = Vector3.zero;
                var c = vis.AddComponent<MeshCollider>(); c.sharedMesh = vis.GetComponent<MeshFilter>().sharedMesh; c.convex = true;
                var b = g.AddComponent<Rigidbody>(); b.mass = k.kg; b.linearDamping = 0.05f; b.angularDamping = 0.25f; b.interpolation = RigidbodyInterpolation.Interpolate; g.AddComponent<Floater>().buoyancy = k.up;
                list.Add(Save(g, k.n));
            }
            Object.DestroyImmediate(all); return list.ToArray();
        }

        static float GroundAt(BeachRealismSet set, float x, float z)
        {
            var px = set.shoreMap; float u = (x - set.shoreRect.x) * set.shoreRect.z, v = (z - set.shoreRect.y) * set.shoreRect.w; return px.GetPixelBilinear(u, v).r + set.seaLevel;
        }

        static GameObject WreckPrefab(Dictionary<string, Material> map, GameObject[] props, BeachRealismSet set)
        {
            var root = new GameObject("Beach_Wreck"); var at = new GameObject("Wreck").transform; at.SetParent(root.transform, false);
            // it ran up the beach bow first; the torn side looks at the player
            const float X = -18.2f, Z = 0.6f; float a = GroundAt(set, X, Z - 7f), b = GroundAt(set, X, Z + 7f);
            at.position = new Vector3(X, (a + b) * 0.5f - 0.08f, Z); at.rotation = Quaternion.Euler(-Mathf.Atan2(b - a, 14f) * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, 5f, 0f);
            var m = Model(ShipModels + "Ship_Wreck.fbx", at); m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity; Dress(m, map);
            foreach (var t in m.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Ship_Wreck_Collider") { t.gameObject.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(t.GetComponent<MeshRenderer>()); }
                else if (t.name == "Ship_Wreck_FallenMast") t.gameObject.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
            }
            // loose cargo: some on the sand, some still bobbing in the shallows
            (int kind, float x, float z, float pitch, float yaw, float up)[] cargo =
            {
                (0, -10.4f, -1.6f, 88f, 30f, 0.34f), (0, -7.3f, 3.6f, 0f, 0f, 0.46f), (1, -12.8f, 2.9f, 0f, 24f, 0.30f), (2, -9.2f, 1.0f, 0f, -18f, 0.27f), (0, -4.4f, -3.4f, 88f, -55f, 0.34f),
                (0, -8.6f, -10.6f, 80f, 10f, 0.5f), (0, -2.2f, -11.8f, 85f, 70f, 0.5f), (1, -12.4f, -10.2f, 4f, 40f, 0.5f), (3, -5.6f, -10.0f, 0f, 65f, 0.4f), (3, 1.8f, -11.0f, 0f, 20f, 0.4f), (4, -14.6f, -11.6f, 0f, -30f, 0.4f), (4, 4.6f, -10.2f, 0f, 80f, 0.4f)
            };
            foreach (var c in cargo)
            {
                if (c.kind >= props.Length) continue; var g = (GameObject)PrefabUtility.InstantiatePrefab(props[c.kind], root.transform);
                g.transform.position = new Vector3(c.x, Mathf.Max(GroundAt(set, c.x, c.z), set.seaLevel - 0.25f) + c.up, c.z); g.transform.rotation = Quaternion.Euler(0f, c.yaw, 0f) * Quaternion.Euler(c.pitch, 0f, 0f);
            }
            return Save(root, "Beach_Wreck");
        }

        static GameObject ShipPrefab(Dictionary<string, Material> map)
        {
            var root = new GameObject("Storm_Ship"); var m = Model(ShipModels + "Ship_Storm.fbx", root.transform); m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity; Dress(m, map);
            foreach (var r in m.GetComponentsInChildren<Renderer>()) if (r.name == "Ship_WaterMask") { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            return Save(root, "Storm_Ship");
        }

        static GameObject ReefPrefab(Material rock)
        {
            var root = new GameObject("Storm_Reef"); var kit = new Dictionary<string, Mesh>(); foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Nature + "Nature_Kit.fbx")) if (o is Mesh m) kit[m.name] = m;
            // local +Z = towards the beach. The middle rock is low: the bow rides up onto it.
            (string k, Vector3 p, Vector3 s, float yaw)[] rocks =
            {
                ("Rock_A", new(0.6f, -2.5f, 1.5f), new(4.6f, 3.3f, 4.2f), 20f), ("Rock_B", new(-2.8f, -2.9f, 4.5f), new(3.6f, 3.4f, 3.6f), 130f), ("Rock_C", new(9.5f, 0.2f, 4f), new(4.2f, 5.6f, 4.0f), 70f), ("Rock_B", new(-11f, 0f, 7f), new(5.0f, 5.4f, 4.4f), 200f),
                ("Rock_A", new(5f, 1.5f, 21f), new(6.8f, 9.0f, 5.6f), 310f), ("Rock_C", new(-8f, 2f, 24f), new(7.2f, 11.5f, 6.4f), 15f), ("Rock_B", new(18f, 1f, 17f), new(6f, 8.6f, 5.6f), 95f), ("Rock_A", new(-21f, 1f, 18f), new(6.5f, 8f, 6f), 160f),
                ("Rock_C", new(14f, -1.6f, -5.5f), new(2.6f, 2.6f, 2.4f), 45f), ("Rock_A", new(-7f, -2.2f, -4f), new(2.8f, 2.7f, 2.6f), 250f)
            };
            foreach (var r in rocks)
            {
                if (!kit.TryGetValue(r.k, out var mesh)) continue; var g = new GameObject(r.k); g.transform.SetParent(root.transform, false); g.transform.localPosition = r.p; g.transform.localRotation = Quaternion.Euler(0f, r.yaw, 0f); g.transform.localScale = r.s;
                g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = rock; var c = g.AddComponent<MeshCollider>(); c.sharedMesh = mesh; c.convex = true;
            }
            return Save(root, "Storm_Reef");
        }
    }
}
