using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gamora.Editor
{
    public static class MadushaEditorUtil
    {
        /// <summary>Deletes every ROOT object in the open scene called `name` (or "name (1)", "name (2)"...).</summary>
        public static void DeleteRoots(string name)
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == name || go.name.StartsWith(name + " ("))
                    Undo.DestroyObjectImmediate(go);
            }
        }

        public static Material GetOrCreateMaterial(string name, Color baseColor, Color? emission = null)
        {
            string path = "Assets/Madusha/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(sh) { name = name };
            m.SetColor("_BaseColor", baseColor);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>URP Lit material: created if missing, colour/smoothness updated if it exists.</summary>
        public static Material Lit(string name, Color baseColor, float smoothness)
        {
            var m = GetOrCreateMaterial(name, baseColor);
            m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>URP Unlit material with an HDR colour (glows; cheap - no real light).</summary>
        public static Material UnlitGlow(string name, Color hdr)
        {
            string path = "Assets/Madusha/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", hdr); m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material GlintMaterial() => UnlitGlow("Mat_PickupGlint", new Color(2.4f, 2.0f, 0.9f));

        /// <summary>Particle material that ships with URP (soft round particle, alpha blended).</summary>
        public static Material ParticleMaterial() =>
            AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");

        /// <summary>Saves a mesh as an asset. If the asset already exists, its data is replaced (keeps the same GUID,
        /// so scenes/prefabs that use it update correctly).</summary>
        public static Mesh SaveMeshAsset(Mesh mesh, string path)
        {
            var dir = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(dir);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            if (mesh.uv != null && mesh.uv.Length == mesh.vertexCount) existing.SetUVs(0, mesh.uv);
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            return existing;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        /// <summary>A readable paper note lying at pos (with a faint green glow so it can be found).
        /// symbols (optional) are drawn as pictures on the note, e.g. the lock code.</summary>
        public static GameObject SpawnNote(Transform parent, Vector3 pos, string title, string body, string[] symbols = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "Note_" + title;
            g.transform.SetParent(parent, true);
            g.transform.position = pos + Vector3.up * 0.03f;
            g.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            g.transform.localScale = new Vector3(0.32f, 0.42f, 1f);
            Object.DestroyImmediate(g.GetComponent<MeshCollider>());
            var b = g.AddComponent<BoxCollider>(); b.size = new Vector3(2.2f, 2f, 2.5f);   // easy to aim at
            g.GetComponent<MeshRenderer>().sharedMaterial = GetOrCreateMaterial("Mat_NoteGlowGreen", new Color(0.8f, 0.85f, 0.6f), new Color(0.25f, 1.2f, 0.3f));   // soft green glow
            var n = g.AddComponent<Gamora.Madusha.NotePickup>(); n.title = title; n.body = body; n.symbols = symbols;
            var lg = new GameObject("NoteLight"); lg.transform.SetParent(g.transform, false);
            lg.transform.position = pos + Vector3.up * 0.5f;
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.4f); l.range = 3f; l.intensity = 1.3f; l.shadows = LightShadows.None;
            return g;
        }
    }
}
