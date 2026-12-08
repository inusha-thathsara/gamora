using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gamora.Madusha
{
    /// <summary>
    /// Replaces one of the scene's own objects with this (better) version while playing:
    /// the original's renderers - and, if asked, its colliders - are switched off at runtime only.
    /// The scene file is never changed, so turning this off brings the original back.
    /// If the original can't be found, this replacement hides itself instead (so nothing is ever doubled).
    /// </summary>
    public class HideOriginal : MonoBehaviour
    {
        [Tooltip("Hierarchy path of the original object, e.g. ArmyCamp_Environment/MilitaryTent_01")]
        public string targetPath;
        public bool hideColliders = true;

        void Start()
        {
            var t = Find(targetPath);
            if (t == null) { gameObject.SetActive(false); return; }
            foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
            if (hideColliders) foreach (var c in t.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.enabled = false;
        }

        public static Transform Find(string path)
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
