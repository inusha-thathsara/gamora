using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// The scene dressing is split into ~20 m chunks. Chunks far from the camera are switched off
    /// (small plants sooner, trees later) - the fog hides the edge. Keeps thousands of plants cheap.
    /// </summary>
    public class ChunkCuller : MonoBehaviour
    {
        public float smallDistance = 70f, treeDistance = 125f;
        Transform[] _small, _trees; Vector3[] _centre; float _next;

        void Start()
        {
            int n = transform.childCount;
            _small = new Transform[n * 2]; _trees = new Transform[n]; _centre = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var c = transform.GetChild(i);
                _centre[i] = c.position;
                _small[i * 2] = c.Find("Sway"); _small[i * 2 + 1] = c.Find("Still"); _trees[i] = c.Find("Trees");
            }
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.3f;
            var cam = Camera.main; if (cam == null) return;
            var p = cam.transform.position;
            for (int i = 0; i < _centre.Length; i++)
            {
                float dx = _centre[i].x - p.x, dz = _centre[i].z - p.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz) - 14f;          // chunk half-diagonal
                Set(_small[i * 2], d < smallDistance); Set(_small[i * 2 + 1], d < smallDistance); Set(_trees[i], d < treeDistance);
            }
        }

        static void Set(Transform t, bool on) { if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
    }
}
