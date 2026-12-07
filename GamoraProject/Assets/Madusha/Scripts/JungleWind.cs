using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Makes every child (trees, bushes, plants) sway in the wind, with gusts.
    /// Put ONE of these on a group object (e.g. "Trees", "Plants"). Children must NOT be Static.
    /// One script moves hundreds of objects cheaply.
    /// </summary>
    public class JungleWind : MonoBehaviour
    {
        [Tooltip("Max lean in degrees (trees ~2, small plants ~6).")]
        public float swayDegrees = 2.5f;
        public float speed = 0.9f;
        [Tooltip("Wind direction (world, flat).")]
        public Vector3 windDirection = new Vector3(1f, 0f, 0.4f);
        [Range(0f, 1f)] public float gustiness = 0.6f;
        /// <summary>Set by the rain: stronger wind in the storm (1 = normal).</summary>
        public static float StormBoost = 1f;

        readonly List<Transform> _items = new();
        readonly List<Quaternion> _base = new();
        readonly List<float> _phase = new();
        readonly List<float> _amp = new();

        void Start()
        {
            foreach (Transform c in transform)
            {
                _items.Add(c); _base.Add(c.localRotation);
                var p = c.position;
                _phase.Add(p.x * 0.13f + p.z * 0.07f);
                // bigger things sway a bit less
                float size = 1f;
                var r = c.GetComponentInChildren<Renderer>();
                if (r != null) size = Mathf.Clamp(r.bounds.size.y, 0.5f, 12f);
                _amp.Add(Mathf.Lerp(1.3f, 0.6f, Mathf.InverseLerp(0.5f, 12f, size)));
            }
        }

        void Update()
        {
            var dir = windDirection; dir.y = 0; if (dir.sqrMagnitude < 0.001f) dir = Vector3.right; dir.Normalize();
            var axisWorld = Vector3.Cross(Vector3.up, dir);   // lean along the wind
            float t = Time.time * speed;
            float gust = 1f + gustiness * (Mathf.PerlinNoise(Time.time * 0.15f, 0.3f) * 2f - 0.6f);
            for (int i = 0; i < _items.Count; i++)
            {
                var tr = _items[i]; if (tr == null) continue;
                float ph = _phase[i];
                float a = (Mathf.Sin(t + ph) * 0.7f + Mathf.Sin(t * 2.3f + ph * 1.7f) * 0.3f + 0.35f) * swayDegrees * _amp[i] * gust * StormBoost;
                var axisLocal = tr.parent != null ? tr.parent.InverseTransformDirection(axisWorld) : axisWorld;
                tr.localRotation = Quaternion.AngleAxis(a, axisLocal) * _base[i];
            }
        }
    }
}
