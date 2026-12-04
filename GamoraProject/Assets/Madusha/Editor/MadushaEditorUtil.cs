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

        /// <summary>A readable paper note lying at pos (with a faint warm light so it can be found).</summary>
        public static GameObject SpawnNote(Transform parent, Vector3 pos, string title, string body)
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
            var n = g.AddComponent<Gamora.Madusha.NotePickup>(); n.title = title; n.body = body;
            var lg = new GameObject("NoteLight"); lg.transform.SetParent(g.transform, false);
            lg.transform.position = pos + Vector3.up * 0.5f;
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.4f); l.range = 3f; l.intensity = 1.3f; l.shadows = LightShadows.None;
            return g;
        }
    }
}
