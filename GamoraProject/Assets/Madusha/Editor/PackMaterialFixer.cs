using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Editor
{
    public static class PackMaterialFixer
    {
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";
        private const string BuiltInStandardShaderName = "Standard";
        private const float AlphaTestCutoffMode = 1f;
        private const float DefaultCutoff = 0.5f;

        private static readonly string[] PackFolders =
        {
            "Assets/JC_StylizedNature_Lite",
            "Assets/JC_StylizedRocks_Lite",
            "Assets/PolyMount"
        };

        [MenuItem("Gamora/Madusha/Fix Pink Nature Materials")]
        public static void FixMaterials()
        {
            var urpLit = Shader.Find(UrpLitShaderName);
            if (urpLit == null)
            {
                EditorUtility.DisplayDialog("Fix Pink Nature Materials", "URP Lit shader not found.", "OK");
                return;
            }

            var existingFolders = System.Array.FindAll(PackFolders, AssetDatabase.IsValidFolder);
            if (existingFolders.Length == 0)
            {
                EditorUtility.DisplayDialog("Fix Pink Nature Materials", "No nature pack folders found.", "OK");
                return;
            }

            var fixedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", existingFolders))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material == null || !NeedsFixing(material))
                {
                    continue;
                }
                ConvertToUrpLit(material, urpLit);
                fixedCount++;
            }

            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Fix Pink Nature Materials", "Fixed " + fixedCount + " material(s).", "OK");
        }

        private static bool NeedsFixing(Material material)
        {
            var shader = material.shader;
            return shader == null || shader.name == BuiltInStandardShaderName || shader.name == "Hidden/InternalErrorShader" || !shader.isSupported;
        }

        private static void ConvertToUrpLit(Material material, Shader urpLit)
        {
            Undo.RecordObject(material, "Fix Pink Nature Materials");

            var mainTexture = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            var mainColor = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            var normalMap = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
            var renderMode = material.HasProperty("_Mode") ? material.GetFloat("_Mode") : 0f;
            var cutoff = material.HasProperty("_Cutoff") ? material.GetFloat("_Cutoff") : DefaultCutoff;
            var usesCutout = Mathf.Approximately(renderMode, AlphaTestCutoffMode) || material.IsKeywordEnabled("_ALPHATEST_ON");

            material.shader = urpLit;
            material.SetTexture("_BaseMap", mainTexture);
            material.SetColor("_BaseColor", mainColor);
            material.SetFloat("_Smoothness", 0f);

            if (normalMap != null)
            {
                material.SetTexture("_BumpMap", normalMap);
                material.EnableKeyword("_NORMALMAP");
            }

            if (usesCutout)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", cutoff);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                material.SetFloat("_AlphaClip", 0f);
                material.DisableKeyword("_ALPHATEST_ON");
                material.renderQueue = -1;
            }

            EditorUtility.SetDirty(material);
        }
    }
}
