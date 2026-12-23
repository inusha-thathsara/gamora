using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>Lets a loose object float: every corner that is under water is pushed up, and moving through water slows it down.
    /// On dry sand nothing happens and it is an ordinary physics object.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Floater : MonoBehaviour
    {
        [Tooltip("1 = floats half under water, 2 = floats high, below 0.5 = sinks.")] public float buoyancy = 1.6f;
        [Tooltip("A soft pull back to where it started, so the waves never carry it away.")] public float tether = 0.35f;
        public float maxDrift = 3f;
        Rigidbody _b; Vector3[] _pts; float _size; Vector3 _home; float _idle;

        void Start()
        {
            _b = GetComponent<Rigidbody>(); _home = transform.position;
            var c = GetComponentInChildren<Collider>(); var e = c != null ? Quaternion.Inverse(transform.rotation) * c.bounds.extents : Vector3.one * 0.3f;
            var mf = GetComponentInChildren<MeshFilter>(); if (mf != null) e = Vector3.Scale(mf.sharedMesh.bounds.extents, mf.transform.lossyScale);
            e = new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z)) * 0.75f; _size = Mathf.Max(0.08f, (e.x + e.y + e.z) / 3f * 1.6f);
            _pts = new[] { new Vector3(e.x, 0, e.z), new Vector3(-e.x, 0, e.z), new Vector3(e.x, 0, -e.z), new Vector3(-e.x, 0, -e.z), new Vector3(0, e.y, 0), new Vector3(0, -e.y, 0) };
        }

        void FixedUpdate()
        {
            if (_pts == null || !RealisticSea.Active) return;
            if (SeaWaves.Ground(_b.position) > 0.5f && _b.position.y > SeaWaves.Level + 0.8f) return;      // well up the beach
            float share = _b.mass * -Physics.gravity.y / _pts.Length, wet = 0f;
            foreach (var q in _pts)
            {
                var p = transform.TransformPoint(q); float under = Mathf.Clamp01((SeaWaves.Height(p) - p.y) / _size + 0.5f);
                if (under <= 0f) continue;
                wet += under / _pts.Length;
                var v = _b.GetPointVelocity(p);
                _b.AddForceAtPosition(Vector3.up * (share * under * buoyancy) - v * (_b.mass / _pts.Length * under * 2.2f), p);
            }
            if (wet < 0.02f) return;
            _b.WakeUp(); _b.AddTorque(-_b.angularVelocity * (_b.mass * 0.05f * wet), ForceMode.Force);
            var away = _home - _b.position; away.y = 0f;
            if (tether > 0f && away.magnitude > maxDrift * 0.3f) _b.AddForce(away * (_b.mass * tether * wet));
            var push = new Vector3(0.12f, 0f, 0.35f) * Mathf.Sin(Time.time * 1.1f + _home.x);           // the swell nudges it back and forth
            _b.AddForce(push * (_b.mass * wet * 0.8f));
        }
    }

    /// <summary>On the player: walking into loose barrels, crates and planks pushes them.</summary>
    public class PropPusher : MonoBehaviour
    {
        public float strength = 2.2f;
        CharacterController _c; float _step; static readonly Collider[] Near = new Collider[24];

        void Awake() { _c = GetComponent<CharacterController>(); if (_c != null) _step = _c.stepOffset; }
        void OnDisable() { if (_c != null) _c.stepOffset = _step; }

        // the player can step up 0.7 m, so he would walk onto a barrel instead of into it: smaller steps while loose cargo is close
        void FixedUpdate()
        {
            if (_c == null) return;
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.down * 0.4f, 1.25f, Near, ~0, QueryTriggerInteraction.Ignore); bool loose = false;
            for (int i = 0; i < n && !loose; i++) { var b = Near[i].attachedRigidbody; loose = b != null && b.TryGetComponent<Floater>(out _); }
            float want = loose ? Mathf.Min(_step, 0.2f) : _step; if (!Mathf.Approximately(_c.stepOffset, want)) _c.stepOffset = want;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var b = hit.rigidbody; if (b == null || b.isKinematic || hit.moveDirection.y < -0.4f) return;
            if (!b.TryGetComponent<Floater>(out _)) return;                                              // only our own loose things
            var dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            float speed = strength * Mathf.Clamp(26f / b.mass, 0.25f, 1.2f), along = Vector3.Dot(b.linearVelocity, dir);
            if (along < speed) b.AddForceAtPosition(dir * ((speed - along) * b.mass * 0.35f), hit.point, ForceMode.Impulse);
        }
    }
}
