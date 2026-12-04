using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Makes a flame mesh and its light flicker.
    /// Put it on Campfire_Flame / WallTorch_Flame (or any glowing object, e.g. GroundFlare).
    /// Drag the Point Light next to it into "Flame Light" (or leave empty to use a child light).
    /// </summary>
    public class FlameFlicker : MonoBehaviour
    {
        [Tooltip("Point light lit by this flame. If empty, uses the first Light in children.")]
        public Light flameLight;
        [Tooltip("Base light intensity.")]
        public float baseIntensity = 2.5f;
        [Tooltip("How much the light flickers (0 = steady).")]
        [Range(0f, 1f)] public float flicker = 0.35f;
        [Tooltip("Flicker speed.")]
        public float speed = 9f;
        [Tooltip("Stretch the flame mesh up/down while flickering.")]
        public bool animateFlameMesh = true;
        [Tooltip("Gently spin the flame so it doesn't look static.")]
        public float spinSpeed = 40f;

        Vector3 _baseScale;
        float _seed;

        void Awake()
        {
            if (flameLight == null) flameLight = GetComponentInChildren<Light>();
            _baseScale = transform.localScale;
            _seed = Random.Range(0f, 100f);
        }

        void Update()
        {
            float t = Time.time * speed + _seed;
            float n = Mathf.PerlinNoise(t, _seed) * 2f - 1f;          // -1..1
            float n2 = Mathf.PerlinNoise(_seed, t * 1.7f) * 2f - 1f;

            if (flameLight != null)
                flameLight.intensity = baseIntensity * (1f + n * flicker);

            if (animateFlameMesh)
            {
                transform.localScale = new Vector3(
                    _baseScale.x * (1f + n2 * 0.08f),
                    _baseScale.y * (1f + n * 0.18f),
                    _baseScale.z * (1f + n2 * 0.08f));
                transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            }
        }
    }
}
