using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Gamora.Madusha;

namespace Gamora.Editor
{
    /// <summary>
    /// Gamora > Madusha > World > 6. Build Rescue Helicopter
    /// Import settings, materials and the prefab the ending uses (Resources/MadushaWorld/RescueHelicopter).
    /// Writes only inside Assets/Madusha. Safe to run again after changing the model or a texture.
    /// </summary>
    public static class RescueHelicopterBuilder
    {
        const string Root = "Assets/Madusha/", Dir = Root + "Models/Helicopter/", Tex = Dir + "Textures/", Mat = Root + "Materials/Helicopter", Model = Dir + "RescueHelicopter.fbx", Prefab = Root + "Resources/MadushaWorld/RescueHelicopter.prefab";

        [MenuItem("Gamora/Madusha/World/6. Build Rescue Helicopter", priority = 6)]
        public static void BuildMenu() { bool ok = Build(); EditorUtility.DisplayDialog("Rescue helicopter", ok ? "Done. The new helicopter is used in the Army Camp ending." : "Something is missing, see the Console.\nThe game will use the original helicopter.", "OK"); }

        public static bool Build()
        {
            MadushaEditorUtil.EnsureFolder(Mat); Textures();
            if (AssetImporter.GetAtPath(Model) is not ModelImporter mi) { Debug.LogError("[Rescue helicopter] missing model " + Model); return false; }

            var map = new Dictionary<string, Material>
            {
                { "RescueHeli_Body", Lit("RescueHeli_Body", null, -1f, "RescueHeli") }, { "RescuePilot_Suit", Lit("RescuePilot_Suit", "n") }, { "RescuePilot_Gear", Lit("RescuePilot_Gear", "n") },
                { "RescuePilot_Skin", Lit("RescuePilot_Skin", "n", 0.38f) }, { "RescuePilot_Boots", Lit("RescuePilot_Boots", "n", 0.25f) },
                { "RescueHeli_Panel", Panel() }, { "RescueHeli_Glass", Glass() }, { "RescueHeli_RotorDisc", Disc("RescueHeli_RotorDisc") }, { "RescueHeli_TailDisc", Disc("RescueHeli_TailDisc") }, { "RescueHeli_Beam", Beam() }
            };
            var hull = map["RescueHeli_Body"]; var glow = T("RescueHeli_Emission.jpg");                             // reflective RESCUE markings: a faint glow so they read at night
            if (hull != null && glow != null) { hull.SetTexture("_EmissionMap", glow); hull.SetColor("_EmissionColor", new Color(0.13f, 0.13f, 0.125f)); hull.EnableKeyword("_EMISSION"); hull.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            var dust = Smoke("RescueHeli_Dust", T("RescueHeli_Dust.png"), 0.9f); var debris = Smoke("RescueHeli_Debris", null, 0.1f);

            mi.importCameras = false; mi.importLights = false; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.isReadable = false; mi.meshCompression = ModelImporterMeshCompression.Low;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.addCollider = false; mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            foreach (var kv in map) if (kv.Value != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            mi.SaveAndReimport();

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Model); if (src == null) { Debug.LogError("[Rescue helicopter] the model did not import"); return false; }
            var root = new GameObject("RescueHelicopter");
            try
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform); m.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                Transform F(string n) { foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; Debug.LogError("[Rescue helicopter] part not found: " + n); return null; }
                var h = root.AddComponent<RescueHeli>();
                h.body = F("Body"); h.mainRotor = F("MainRotor"); h.tailRotor = F("TailRotor"); h.doorL = F("Door_L"); h.doorR = F("Door_R"); h.pilotBody = F("PilotBody"); h.pilotHead = F("PilotHead");
                h.mainDisc = F("MainDisc")?.GetComponent<Renderer>(); h.tailDisc = F("TailDisc")?.GetComponent<Renderer>(); h.beam = F("Beam")?.GetComponent<MeshFilter>(); h.dust = dust; h.debris = debris;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    bool fx = r.name.EndsWith("Disc") || r.name == "Beam"; r.shadowCastingMode = fx ? ShadowCastingMode.Off : ShadowCastingMode.On; r.receiveShadows = !fx;
                    var ms = r.sharedMaterials;                                                                       // never leave a part on the model's own grey material
                    for (int i = 0; i < ms.Length; i++) if (ms[i] != null && map.TryGetValue(ms[i].name, out var good)) ms[i] = good;
                    r.sharedMaterials = ms;
                }
                bool ok = h.Complete(out var why) && h.pilotHead != null && h.pilotBody != null && h.beam != null;
                if (!ok) { Debug.LogError("[Rescue helicopter] not saved: " + (why ?? "a part is missing")); return false; }
                PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool saved); AssetDatabase.SaveAssets();
                if (saved) Debug.Log("[Rescue helicopter] built: " + Prefab); else Debug.LogError("[Rescue helicopter] the prefab could not be saved");
                return saved;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Textures()
        {
            foreach (var f in Directory.GetFiles(Tex))
            {
                if (f.EndsWith(".meta")) continue; var p = f.Replace('\\', '/'); var n = Path.GetFileNameWithoutExtension(p);
                if (AssetImporter.GetAtPath(p) is not TextureImporter i) continue;
                bool normal = n.EndsWith("Normal"), soft = n.EndsWith("Disc") || n.EndsWith("Dust");
                i.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; i.sRGBTexture = !normal && !n.EndsWith("MetallicSmoothness"); i.mipmapEnabled = true; i.wrapMode = soft ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                i.alphaIsTransparency = soft; i.anisoLevel = 6; i.maxTextureSize = n == "RescueHeli_BaseColor" ? 4096 : 2048; i.textureCompression = TextureImporterCompression.CompressedHQ; i.SaveAndReimport();
            }
        }

        static Texture2D T(string n) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + n); if (t == null) Debug.LogError("[Rescue helicopter] missing texture " + n); return t; }
        static Material Make(string name, string shader)
        {
            var sh = Shader.Find(shader); if (sh == null) { Debug.LogError("[Rescue helicopter] missing shader " + shader); return null; }
            string p = $"{Mat}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); } else m.shader = sh;
            EditorUtility.SetDirty(m); return m;
        }
        static Material Lit(string name, string normal, float smooth = -1f, string tex = null)
        {
            var m = Make(name, "Universal Render Pipeline/Lit"); if (m == null) return null;
            m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", T((tex ?? name) + "_BaseColor.jpg")); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth < 0f ? 1f : smooth);
            if (normal != null) { m.SetTexture("_BumpMap", T((tex ?? name) + "_Normal.jpg")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            if (smooth < 0f) { m.SetTexture("_MetallicGlossMap", T((tex ?? name) + "_MetallicSmoothness.png")); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            return m;
        }
        static Material Panel()
        {
            var m = Make("RescueHeli_Panel", "Universal Render Pipeline/Lit"); if (m == null) return null; var t = T("RescueHeli_Panel.jpg");
            m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", new Color(0.35f, 0.35f, 0.35f)); m.SetFloat("_Smoothness", 0.5f); m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", Color.white * 0.7f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; return m;
        }
        static void Transparent(Material m, BlendMode src, BlendMode dst, float cull)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", (float)src); m.SetFloat("_DstBlend", (float)dst); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", cull);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
        }
        static Material Glass()
        {
            var m = Make("RescueHeli_Glass", "Universal Render Pipeline/Lit"); if (m == null) return null;
            Transparent(m, BlendMode.One, BlendMode.OneMinusSrcAlpha, 2f); m.SetFloat("_BlendModePreserveSpecular", 1f); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetColor("_BaseColor", new Color(0.03f, 0.05f, 0.055f, 0.2f)); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.93f); return m;
        }
        static Material Disc(string name)
        {
            var m = Make(name, "Universal Render Pipeline/Unlit"); if (m == null) return null;
            Transparent(m, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, 0f); m.SetTexture("_BaseMap", T(name + ".png")); m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.85f)); return m;
        }
        static Material Beam() { var m = Make("RescueHeli_Beam", "Gamora/Light Beam"); if (m == null) return null; m.SetColor("_Color", new Color(0.62f, 0.68f, 0.78f)); m.SetFloat("_Strength", 0.4f); return m; }
        static Material Smoke(string name, Texture2D tex, float soft)
        {
            var m = Make(name, "Universal Render Pipeline/Particles/Simple Lit"); if (m == null) return null;
            Transparent(m, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, 0f); if (tex != null) m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0f); m.SetFloat("_SpecularHighlights", 0f);
            if (tex != null) { m.SetFloat("_SoftParticlesEnabled", 1f); m.EnableKeyword("_SOFTPARTICLES_ON"); m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / soft, 0f, 0f)); }
            return m;
        }
    }
}
