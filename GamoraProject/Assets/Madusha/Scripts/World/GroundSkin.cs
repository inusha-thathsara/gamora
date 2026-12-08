using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gamora.Madusha
{
    /// <summary>
    /// A textured copy of one of the scene's ground meshes (made by the World Dressing builder).
    /// At runtime it hides the original flat-coloured ground renderer (only while playing - the scene file is untouched).
    /// Colliders are not touched, so walking is exactly the same.
    /// </summary>
    public class GroundSkin : MonoBehaviour
    {
        [Tooltip("Hierarchy path of the original renderer, e.g. Beach_Environment/BeachTerrain")]
        public string targetPath;

        void Start()
        {
            var t = Find(targetPath);
            if (t == null) { gameObject.SetActive(false); return; }        // original not found: keep the original look
            var r = t.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
        }

        static Transform Find(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name != rootName) continue;
                var t = slash < 0 ? go.transform : go.transform.Find(path.Substring(slash + 1));
                if (t != null) return t;
            }
            return null;
        }
    }
}
