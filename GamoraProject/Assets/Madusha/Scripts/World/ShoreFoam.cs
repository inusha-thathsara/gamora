using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Foam where the sea meets the sand (made by the World Dressing builder): it slowly washes in and out
    /// and drifts, like small waves lapping on the beach.
    /// </summary>
    public class ShoreFoam : MonoBehaviour
    {
        public float period = 5.5f;
        Material _m; Vector3 _base; Vector2 _off;

        void Start()
        {
            gameObject.SetActive(false); return;      // switched off: the particle shader showed coloured artefacts on some GPUs
#pragma warning disable CS0162
            var r = GetComponent<Renderer>();
            if (r == null) { enabled = false; return; }
            _m = r.material;                          // runtime copy
            _base = transform.position;
#pragma warning restore CS0162
        }

        void Update()
        {
            if (_m == null) return;
            float w = Mathf.Sin(Time.time * Mathf.PI * 2f / period);
            float a = 0.45f + 0.35f * Mathf.Max(0f, w);                       // brighter as a wave comes in
            if (_m.HasProperty("_BaseColor")) _m.SetColor("_BaseColor", new Color(1f, 1f, 1f, a));
            _off += new Vector2(0.01f, 0.006f) * Time.deltaTime;
            if (_m.HasProperty("_BaseMap")) _m.SetTextureOffset("_BaseMap", _off + new Vector2(w * 0.02f, 0f));
            transform.position = _base + Vector3.up * (0.03f * w);
        }
    }
}
