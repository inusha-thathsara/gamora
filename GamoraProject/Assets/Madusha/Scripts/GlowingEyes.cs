using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>One watcher at a time uses the group's shared, terrain-placed hiding spots.</summary>
    public class GlowingEyes : MonoBehaviour
    {
        public Transform player;
        public Transform[] eyes;
        public Light glow;
        public Vector3[] otherSpots;
        public float vanishDistance = 9f;
        public float stareAngle = 6f;
        [Range(0f, 1f)] public float nightBoost;

        float _baseIntensity, _nextVisit, _arrival, _departure, _blink, _attention;
        bool _curious, _watching;
        Vector3 _perch;

        void Awake()
        {
            Show(false);
            // Legacy Jungle scenes contain twelve siblings with the same location list.
            var group = transform.parent;
            if (group && group.GetComponentInChildren<GlowingEyes>(true) != this)
                enabled = false;
        }

        void Start()
        {
            if (!player)
            {
                var stats = FindAnyObjectByType<Gamora.Player.PlayerStats>();
                if (stats) player = stats.transform;
            }
            if (glow) _baseIntensity = glow.intensity;
            foreach (var eye in eyes)
            {
                if (!eye) continue;
                foreach (var r in eye.GetComponents<Renderer>()) r.enabled = false;
                StoryFX.EyeGlow(eye, Vector3.zero, 0.30f);
            }
            _nextVisit = Time.time + Random.Range(10f, 16f);
        }

        bool Visible(Transform view, Vector3 point)
        {
            Vector3 offset = point - view.position;
            float distance = offset.magnitude;
            return distance > vanishDistance && distance < 30f &&
                   Vector3.Angle(view.forward, offset) < 60f &&
                   !Physics.Linecast(view.position, point, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void Update()
        {
            float now = Time.time;
            if (!player || Time.timeScale == 0f || (!_watching && now < _nextVisit)) return;
            var camera = Camera.main;
            if (!camera || !camera.transform.IsChildOf(player)) return;
            var view = camera.transform;
            if (!_watching)
            {
                _nextVisit = now + 1.5f;
                if (otherSpots == null || otherSpots.Length == 0) return;
                int first = Random.Range(0, otherSpots.Length);
                for (int i = 0; i < otherSpots.Length; i++)
                {
                    var spot = otherSpots[(first + i) % otherSpots.Length];
                    if (!Visible(view, spot) || Vector3.Angle(view.forward, spot - view.position) < 10f) continue;
                    _perch = spot;
                    _curious = !_curious;
                    _arrival = now;
                    _departure = now + (_curious ? 6f : 3.5f);
                    _blink = now + Random.Range(1.1f, 2.2f);
                    _attention = 0f;
                    _watching = true;
                    break;
                }
                if (!_watching) return;
            }

            var direction = view.position - _perch;
            bool staring = Vector3.Angle(view.forward, -direction) < stareAngle;
            _attention = staring ? _attention + Time.deltaTime : 0f;
            bool noticed = _attention >= (_curious ? 0.95f : 0.18f);
            if (noticed || now >= _departure || !Visible(view, _perch))
            {
                Show(false);
                _watching = false;
                _nextVisit = now + Random.Range(18f, 32f);
                if (noticed && _curious && direction.magnitude > vanishDistance)
                    JungleAmbience.I?.PlayGrowlAt(_perch);
                return;
            }

            // Open slowly, blink once or twice, then lower the head before retreating.
            float age = now - _arrival;
            float retreat = Mathf.Max(Mathf.InverseLerp(0.4f, 0f, _departure - now),
                                      Mathf.Clamp01(_attention / (_curious ? 0.95f : 0.18f)));
            float tilt = _curious ? 14f * Mathf.SmoothStep(0f, 1f, age - 0.5f) : -5f;
            direction.y = 0f;
            transform.position = _perch - Vector3.up * (0.16f * retreat + 0.09f * Mathf.Clamp01(1f - age * 3f));
            transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0, 0, tilt);
            float blink = now - _blink;
            bool closed = (blink >= 0f && blink < 0.12f) || (!_curious && blink >= 0.24f && blink < 0.35f);
            Show(!closed);
            if (glow) glow.intensity = _baseIntensity * (1f + nightBoost);
        }

        void Show(bool on)
        {
            if (eyes != null) foreach (var e in eyes) if (e && e.gameObject.activeSelf != on) e.gameObject.SetActive(on);
            if (glow) glow.enabled = on;
        }

        void OnDisable() => Show(false);
    }
}
