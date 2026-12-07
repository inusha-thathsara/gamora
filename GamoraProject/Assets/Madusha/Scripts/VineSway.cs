using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Sways hanging vines. Put it on a *_Vines object (CreepyTree_A_Vines etc.).
    /// The vine models store a sway weight in UV2.x: 0 where the vine hangs from the
    /// branch, 1 at the free end, so the tops stay attached and the ends swing.
    /// Model import setting needed: Read/Write = ON.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class VineSway : MonoBehaviour
    {
        [Header("Sway")]
        [Tooltip("How far the vine ends move (metres).")]
        public float strength = 0.25f;
        [Tooltip("Swing speed.")]
        public float speed = 1.2f;
        [Tooltip("Small random gusts on top of the base swing.")]
        public float gustiness = 0.5f;

        [Header("Night")]
        [Tooltip("Multiply strength by this at night (creepier movement).")]
        public float nightMultiplier = 2.5f;
        [Tooltip("Set true from a day/night script, or tick it yourself to test.")]
        public bool isNight = false;
        [Tooltip("How fast it blends between day and night strength.")]
        public float blendSpeed = 0.5f;

        Mesh _mesh;
        Vector3[] _base, _work;
        float[] _w;
        float _phase, _current = 1f;
        Renderer _r; Bounds _bounds; int _salt;
        [Tooltip("Vines further away than this don't animate (saves CPU).")]
        public float maxDistance = 45f;

        void Start()
        {
            var mf = GetComponent<MeshFilter>();
            _mesh = mf.mesh;                       // instance copy, safe to edit
            _base = _mesh.vertices;
            _work = new Vector3[_base.Length];
            var uv2 = new List<Vector2>();
            _mesh.GetUVs(1, uv2);
            _w = new float[_base.Length];
            for (int i = 0; i < _base.Length; i++)
                _w[i] = i < uv2.Count ? Mathf.Clamp01(uv2[i].x) : 0f;
            if (uv2.Count == 0)
                Debug.LogWarning($"{name}: no UV2 sway data found. Is this a *_Vines model?", this);
            _phase = Random.Range(0f, 100f);
            _r = GetComponent<Renderer>(); _salt = Random.Range(0, 2);
            _bounds = _mesh.bounds; _bounds.Expand(strength * nightMultiplier * 2.5f);
            _mesh.bounds = _bounds;
        }

        void Update()
        {
            if (_mesh == null) return;
            if (_r != null && !_r.isVisible) return;                                   // off screen: no work
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > maxDistance * maxDistance) return;
            if (((Time.frameCount + _salt) & 1) == 1) return;               // every 2nd frame is plenty
            float target = isNight ? nightMultiplier : 1f;
            _current = Mathf.MoveTowards(_current, target, blendSpeed * Time.deltaTime);
            float t = Time.time * speed + _phase;
            float amp = strength * _current;

            for (int i = 0; i < _base.Length; i++)
            {
                float w = _w[i] * _w[i];           // ends move most
                Vector3 p = _base[i];
                if (w > 0f)
                {
                    float k = p.x * 0.7f + p.z * 0.5f; // each vine out of sync
                    float gust = Mathf.PerlinNoise(t * 0.3f, k) * gustiness;
                    p.x += Mathf.Sin(t + k) * amp * w * (1f + gust);
                    p.z += Mathf.Cos(t * 0.8f + k * 1.3f) * amp * 0.6f * w;
                }
                _work[i] = p;
            }
            _mesh.vertices = _work;
            _mesh.bounds = _bounds;
        }
    }
}
