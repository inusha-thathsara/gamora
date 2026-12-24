using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// The ship of the prologue as a real physics body: 21 points along the hull are lifted by the waves, so it climbs, rolls and
    /// slams by itself. When it hits the reef hard enough the masts snap off, the rigging goes and the cargo is thrown around.
    /// </summary>
    public sealed class StormShip : MonoBehaviour
    {
        const float Mass = 60000f, Draft = 1.55f;
        public Rigidbody Body { get; private set; }
        public bool Broken { get; private set; }
        public Vector3 Heading = Vector3.forward; public float Speed = 5f;
        public System.Action<Vector3> Hit;
        readonly List<Vector3> _pts = new(); readonly List<Light> _lamps = new(); readonly List<GameObject> _loose = new();
        Transform _fore, _main, _rig; Vector3 _lastV; float _age; ParticleSystem _spray; float _nextSpray; BeachRealismSet _set;

        public static StormShip Spawn(BeachRealismSet set, Vector3 pos, Vector3 heading)
        {
            var go = Instantiate(set.stormShip, pos, Quaternion.LookRotation(heading)); go.name = "Storm Ship";
            var s = go.AddComponent<StormShip>(); s._set = set; s.Heading = heading; s.Build(); return s;
        }

        void Build()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Ship_ForeTop") _fore = t; else if (t.name == "Ship_MainTop") _main = t; else if (t.name == "Ship_Rigging") _rig = t;
                else if (t.name.StartsWith("Lantern_"))
                {
                    var l = t.gameObject.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.70f, 0.42f); l.range = 9f; l.intensity = 2.1f; l.shadows = LightShadows.None; _lamps.Add(l);
                }
                else if (t.name == "Ship_Hull")
                {
                    var c = t.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh; c.convex = true;
                    c.material = new PhysicsMaterial { dynamicFriction = 0.55f, staticFriction = 0.6f, bounciness = 0.02f };
                }
            }
            Body = gameObject.AddComponent<Rigidbody>(); Body.mass = Mass; Body.interpolation = RigidbodyInterpolation.Interpolate; Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.automaticCenterOfMass = false; Body.centerOfMass = new Vector3(0f, -1.25f, 0f);
            Body.automaticInertiaTensor = false; Body.inertiaTensor = new Vector3(Mass * 15f, Mass * 16f, Mass * 5.2f); Body.inertiaTensorRotation = Quaternion.identity;
            Body.linearDamping = 0.02f; Body.angularDamping = 0.12f; Body.linearVelocity = Heading * Speed;
            for (int z = -3; z <= 3; z++) for (int x = -1; x <= 1; x++) _pts.Add(new Vector3(x * 2.25f * (1f - Mathf.Abs(z) * 0.12f), -Draft, z * 1.95f));
            _spray = Spray.Make(_set, transform, false);
        }

        void FixedUpdate()
        {
            _age += Time.fixedDeltaTime;
            float each = Mass * 9.81f / _pts.Count, spring = each / Draft, damp = 2f * 0.34f * Mathf.Sqrt(spring * Mass / _pts.Count), wet = 0f;
            foreach (var q in _pts)
            {
                var p = transform.TransformPoint(q); float under = Mathf.Clamp(SeaWaves.Height(p) - p.y, 0f, Draft * 2.4f); if (under <= 0f) continue;
                float w = Mathf.Clamp01(under / Draft); wet += w / _pts.Count;
                Body.AddForceAtPosition(Vector3.up * (spring * under * (Broken ? 0.86f : 1f) - Body.GetPointVelocity(p).y * damp * w), p);     // (broken: it takes on water)
            }
            var v = Body.linearVelocity;
            if (!Broken)
            {
                var want = Heading * Speed; Body.AddForce(new Vector3(want.x - v.x, 0f, want.z - v.z) * (Mass * 0.9f * wet));
                float turn = Vector3.SignedAngle(new Vector3(transform.forward.x, 0f, transform.forward.z), Heading, Vector3.up) * Mathf.Deg2Rad;
                Body.AddTorque(Vector3.up * ((turn * 1.6f - Body.angularVelocity.y * 1.8f) * Mass * 16f * wet));
            }
            else Body.AddForce(new Vector3(-v.x, 0f, -v.z) * (Mass * 0.5f * wet));
            Body.AddRelativeTorque(new Vector3(-transform.InverseTransformDirection(Body.angularVelocity).x * 0.55f * Mass * 15f, 0f, -transform.InverseTransformDirection(Body.angularVelocity).z * 0.35f * Mass * 5.2f) * wet);

            // the bow slams into a wave: spray
            var bow = transform.TransformPoint(new Vector3(0f, 0.6f, 6.6f)); float dig = SeaWaves.Height(bow) - bow.y;
            if (dig > 0.1f && Time.time > _nextSpray && _age > 1.5f)
            {
                _nextSpray = Time.time + 0.16f; int n = (int)Mathf.Lerp(14f, 60f, Mathf.InverseLerp(0.1f, 1.4f, dig));
                foreach (var side in new[] { -1f, 1f }) Spray.Burst(_spray, bow + transform.right * side * 0.7f, transform.right * side * 3.6f + Vector3.up * 5.2f + Heading * Speed * 0.6f, n / 2, 1f);
            }
            _lastV = v;
        }

        void OnCollisionEnter(Collision c)
        {
            if (Broken || _age < 1f || c.rigidbody != null) return;
            float hard = Vector3.Dot(_lastV, Heading); if (hard < 2.2f) return;
            Break(c.GetContact(0).point);
        }

        /// <summary>
        /// Safety net for the film: if no hard hit came in time (too slow, blocked, or it slipped past the rock) the ship breaks anyway.
        /// If it is not at the reef it is put there first, so the picture is always the same. Does nothing if it already broke.
        /// </summary>
        public void BreakOnReef(Vector3 reef)
        {
            if (Broken) return;
            float gap = Vector3.Dot(reef - transform.position, Heading);
            if (gap > 12f || gap < 0f)
            {
                var p = reef - Heading * 10f; p.y = SeaWaves.Height(p) + 0.3f; var r = Quaternion.LookRotation(Heading);      // 10 m: the bow just reaches the rock
                transform.SetPositionAndRotation(p, r); Body.position = p; Body.rotation = r;
            }
            _lastV = Heading * Mathf.Max(Speed, Vector3.Dot(_lastV, Heading));                                             // the masts and cargo need the speed of a real hit
            Break(transform.TransformPoint(new Vector3(0f, 0.6f, 6.4f)));
        }

        void Break(Vector3 at)
        {
            Broken = true;
            if (_rig != null) _rig.gameObject.SetActive(false);
            Snap(_fore, 700f, 11f, 1.9f, 0.55f); Snap(_main, 520f, 7f, 1.25f, -0.35f);
            // it rides up onto the rock and rolls over
            Body.linearVelocity = _lastV * 0.28f + Vector3.up * 1.6f; Body.angularVelocity = transform.right * -0.42f + transform.forward * 0.62f;
            for (int i = 0; i < 26 && _set.floatingProps != null && _set.floatingProps.Length > 0; i++)
            {
                var src = _set.floatingProps[i % _set.floatingProps.Length]; if (src == null) continue;
                var p = transform.TransformPoint(new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(1.4f, 2.6f), Random.Range(-3f, 6.4f)));
                var g = Instantiate(src, p, Random.rotation); _loose.Add(g); var b = g.GetComponent<Rigidbody>(); if (b == null) continue;
                b.linearVelocity = _lastV * Random.Range(0.5f, 1.15f) + transform.right * Random.Range(-5f, 5f) + Vector3.up * Random.Range(2.5f, 7.5f); b.angularVelocity = Random.insideUnitSphere * 9f;
                if (g.TryGetComponent<Floater>(out var f)) f.tether = 0f;
                foreach (var col in g.GetComponentsInChildren<Collider>()) foreach (var mine in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, mine);
            }
            for (int i = 0; i < 7; i++) Spray.Burst(_spray, at + Random.insideUnitSphere * 1.8f, Vector3.up * Random.Range(7f, 13f) + Random.insideUnitSphere * 5f - Heading * 2f, 130, 1.9f);
            Hit?.Invoke(at);
        }

        // the mast breaks at its joint and falls forward and to one side
        void Snap(Transform mast, float mass, float length, float forward, float side)
        {
            if (mast == null) return;
            mast.SetParent(null, true); _loose.Add(mast.gameObject);
            var b = mast.gameObject.AddComponent<Rigidbody>(); b.mass = mass; b.interpolation = RigidbodyInterpolation.Interpolate; b.automaticCenterOfMass = false; b.centerOfMass = new Vector3(0f, length * 0.4f, 0f);
            b.automaticInertiaTensor = false; b.inertiaTensor = new Vector3(mass * length * length / 9f, mass * 3f, mass * length * length / 9f); b.inertiaTensorRotation = Quaternion.identity;
            b.linearVelocity = _lastV * 0.75f + Vector3.up * 0.8f; b.angularVelocity = transform.right * (forward * 0.75f) + transform.forward * side;
            // still hangs on by its ropes for the first moment
            var j = mast.gameObject.AddComponent<ConfigurableJoint>(); j.connectedBody = Body; j.anchor = Vector3.zero; j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Limited;
            j.linearLimit = new SoftJointLimit { limit = 0.9f }; j.enableCollision = false; j.breakForce = mass * 160f;
        }

        void Update()
        {
            for (int i = 0; i < _lamps.Count; i++)
            {
                var l = _lamps[i]; if (l == null) continue;
                float want = 2.1f * (0.78f + 0.35f * Mathf.PerlinNoise(Time.time * 6f, i * 7.3f));
                if (Broken) want *= Mathf.PerlinNoise(Time.time * 17f, i * 3.1f) > 0.42f + i * 0.06f ? 1f : 0.05f;
                l.intensity = Mathf.Lerp(l.intensity, want, Time.deltaTime * 18f);
            }
        }

        void OnDestroy() { foreach (var g in _loose) if (g != null) Destroy(g); }
    }

    /// <summary>White water: one particle system, bursts wherever they are needed.</summary>
    public static class Spray
    {
        public static ParticleSystem Make(BeachRealismSet set, Transform parent, bool local)
        {
            var go = new GameObject("Spray"); go.SetActive(false); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); var m = ps.main; m.playOnAwake = true; m.loop = true; m.startLifetime = 1.5f; m.startSpeed = 0f; m.maxParticles = 4000; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = 0.85f;
            var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
            var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.42f, 0.06f), new GradientAlphaKey(0.20f, 0.45f), new GradientAlphaKey(0f, 1f) }); c.color = g;
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.30f, 1f, 2.3f));
            var r = ps.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = set.spray; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.maxParticleSize = 1.5f;
            go.SetActive(true); return ps;
        }

        public static void Burst(ParticleSystem ps, Vector3 at, Vector3 velocity, int count, float size)
        {
            if (ps == null) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                e.position = at + Random.insideUnitSphere * 0.55f * size; e.velocity = velocity * Random.Range(0.35f, 1.15f) + Random.insideUnitSphere * velocity.magnitude * 0.33f;
                e.startSize = Mathf.Lerp(0.18f, 1.5f, Random.value * Random.value) * size; e.startLifetime = Random.Range(0.7f, 1.7f); e.rotation = Random.Range(0f, 360f); ps.Emit(e, 1);
            }
        }
    }
}
