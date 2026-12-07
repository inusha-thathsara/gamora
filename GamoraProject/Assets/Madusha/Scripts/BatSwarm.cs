using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// The first time the player comes near the cave, a swarm of bats bursts out of it:
    /// they fly from deep inside along the tunnel (route), out of the mouth, over the player and away into the sky.
    /// The route is baked by "Set Up Cave Gameplay".
    /// </summary>
    public class BatSwarm : MonoBehaviour
    {
        public Vector3[] route;
        [Tooltip("Distance along the route where the cave mouth is (bats spread out after it).")]
        public float mouthDistance = 30f;
        public Vector3 triggerPoint;
        public float triggerDistance = 18f;
        public int count = 26;
        public Material batMaterial;
        public float tunnelSpread = 1.1f;

        class Bat { public Transform t, wl, wr; public float s, speed, ph, delay; public Vector2 off; public bool live; }
        readonly List<Bat> _bats = new();
        Transform _player; bool _done; float _clock, _total; float[] _len;
        static Mesh _body, _wing;

        void Start()
        {
            var p = FindAnyObjectByType<Gamora.Player.PlayerStats>();
            if (p) _player = p.transform;
            if (route == null || route.Length < 2) { enabled = false; return; }
            _len = new float[route.Length];
            for (int i = 1; i < route.Length; i++) _len[i] = _len[i - 1] + Vector3.Distance(route[i - 1], route[i]);
            _total = _len[route.Length - 1];
        }

        void Update()
        {
            if (!_done)
            {
                if (_player != null && (_player.position - triggerPoint).sqrMagnitude < triggerDistance * triggerDistance) Release();
                return;
            }
            if (_bats.Count == 0) { enabled = false; return; }
            float dt = Time.deltaTime; _clock += dt;
            for (int i = _bats.Count - 1; i >= 0; i--)
            {
                var b = _bats[i];
                if (_clock < b.delay) continue;
                if (!b.live) { b.live = true; b.t.gameObject.SetActive(true); }
                b.s += b.speed * dt;
                if (b.s >= _total) { Destroy(b.t.gameObject); _bats.RemoveAt(i); continue; }
                Sample(b.s, out var pos, out var dir);
                float outside = Mathf.InverseLerp(mouthDistance, mouthDistance + 10f, b.s);
                var right = Vector3.Cross(Vector3.up, dir); if (right.sqrMagnitude < 0.001f) right = Vector3.right; right.Normalize();
                var up = Vector3.Cross(dir, right);
                float k = tunnelSpread * (1f + outside * 5f);
                float t = _clock * 3f + b.ph;
                var wob = right * (b.off.x * k + Mathf.Sin(t) * 0.35f) + up * (b.off.y * k * 0.6f + Mathf.Sin(t * 1.4f) * 0.3f);
                b.t.position = pos + wob;
                b.t.rotation = Quaternion.LookRotation(dir, up) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.7f) * 25f);
                float flap = Mathf.Sin(_clock * 24f + b.ph * 3f) * 60f;
                b.wl.localRotation = Quaternion.Euler(0f, 0f, -flap);
                b.wr.localRotation = Quaternion.Euler(0f, 0f, flap);
            }
        }

        void Release()
        {
            _done = true;
            if (_body == null) BuildMeshes();
            var mat = batMaterial;
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.color = new Color(0.04f, 0.03f, 0.035f); }
            for (int i = 0; i < count; i++)
            {
                var root = new GameObject("Bat"); root.transform.SetParent(transform, false);
                root.transform.localScale = Vector3.one * Random.Range(1.4f, 1.9f);
                Part(root.transform, "Body", _body, mat, Vector3.zero, Vector3.one);
                var wr = Part(root.transform, "WingR", _wing, mat, new Vector3(0.02f, 0.005f, 0f), Vector3.one);
                var wl = Part(root.transform, "WingL", _wing, mat, new Vector3(-0.02f, 0.005f, 0f), new Vector3(-1f, 1f, 1f));
                root.SetActive(false);
                var off = Random.insideUnitCircle;
                _bats.Add(new Bat { t = root.transform, wl = wl, wr = wr, s = Random.Range(0f, 4f), speed = Random.Range(8.5f, 12.5f),
                    ph = Random.Range(0f, 10f), delay = i * 0.05f + Random.Range(0f, 0.5f), off = off });
            }
            StartCoroutine(Sounds());
        }

        IEnumerator Sounds()
        {
            var a = JungleAmbience.I;
            Sample(Mathf.Max(0f, mouthDistance - 6f), out var inside, out _);
            Sample(mouthDistance, out var mouth, out _);
            a?.PlayFlutterAt(inside);
            a?.PlayScreechAt(inside + Vector3.up);
            yield return new WaitForSeconds(1.2f);
            MadushaScreenFX.I.Message("A swarm of bats bursts out of the cave!", 2.5f);
            for (int i = 0; i < 4; i++)
            {
                a?.PlayFlutterAt(mouth + Random.insideUnitSphere * 3f);
                if (i % 2 == 0) a?.PlayScreechAt(mouth + Vector3.up * 2f + Random.insideUnitSphere * 3f);
                yield return new WaitForSeconds(0.6f);
            }
        }

        void Sample(float s, out Vector3 pos, out Vector3 dir)
        {
            int i = 1;
            while (i < route.Length - 1 && _len[i] < s) i++;
            float t = Mathf.InverseLerp(_len[i - 1], _len[i], s);
            pos = Vector3.Lerp(route[i - 1], route[i], t);
            dir = (route[i] - route[i - 1]).normalized;
        }

        static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 lp, Vector3 ls)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.transform.localPosition = lp; g.transform.localScale = ls;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }

        static void BuildMeshes()
        {
            // body: a small pointed diamond, facing +Z
            var v = new[] { new Vector3(0, 0, 0.09f), new Vector3(0, 0, -0.07f), new Vector3(-0.03f, 0, 0), new Vector3(0.03f, 0, 0), new Vector3(0, 0.028f, 0), new Vector3(0, -0.022f, 0) };
            int[] tri = { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 };
            var both = new List<int>(tri);
            for (int i = 0; i < tri.Length; i += 3) { both.Add(tri[i]); both.Add(tri[i + 2]); both.Add(tri[i + 1]); }   // double-sided
            _body = Flat(v, both.ToArray(), "BatBody");
            // wing: a fan from the shoulder (double-sided), with a jagged trailing edge
            var pts = new[] { new Vector3(0, 0, 0.035f), new Vector3(0.09f, 0.012f, 0.055f), new Vector3(0.2f, 0f, 0.015f), new Vector3(0.165f, 0f, -0.04f),
                              new Vector3(0.11f, 0f, -0.018f), new Vector3(0.065f, 0f, -0.06f), new Vector3(0.02f, 0f, -0.035f) };
            var wv = new List<Vector3> { Vector3.zero }; wv.AddRange(pts);
            var wt = new List<int>();
            for (int i = 1; i < wv.Count - 1; i++) { wt.Add(0); wt.Add(i); wt.Add(i + 1); }
            int c = wt.Count; for (int i = 0; i < c; i += 3) { wt.Add(wt[i]); wt.Add(wt[i + 2]); wt.Add(wt[i + 1]); }
            _wing = Flat(wv.ToArray(), wt.ToArray(), "BatWing");
        }

        // un-shared vertices so every face gets its own flat normal (works for double-sided too)
        static Mesh Flat(Vector3[] v, int[] tri, string name)
        {
            var vv = new Vector3[tri.Length]; var tt = new int[tri.Length];
            for (int i = 0; i < tri.Length; i++) { vv[i] = v[tri[i]]; tt[i] = i; }
            var m = new Mesh { name = name, vertices = vv, triangles = tt };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
