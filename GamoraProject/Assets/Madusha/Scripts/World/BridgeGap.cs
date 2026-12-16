using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Army Camp rope bridge, broken in the middle: a stretch of planks has snapped and fallen into the gorge, so
    /// you have to take a run and JUMP. The team's bridge is one mesh (planks and ropes together), so at runtime we
    /// measure its real deck (height along its length, width) with raycasts, hide that one mesh and its collider,
    /// and rebuild the bridge on exactly that line: planks with a gap, dangling broken boards at the edges, rope
    /// rails, hangers, end posts, invisible side walls. The scene and the team's assets are not changed.
    /// </summary>
    public class BridgeGap : MonoBehaviour
    {
        public static bool Ready { get; private set; }
        public static Bounds Deck { get; private set; }                 // the walkable span (for BridgeFall)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Ready = false; }

        const float GapLength = 1.9f, PlankStep = 0.3f, PlankDepth = 0.24f, PlankThick = 0.07f;
        const int Samples = 48;

        Material _wood, _woodDark, _rope;

        void Awake() { Ready = false; }

        IEnumerator Start()
        {
            yield return null; yield return null;                       // after the team's controller made its deck box
            MeshRenderer bridgeR = null; MeshCollider bridgeC = null;
            foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                var nm = m.name;                                          // "Bridge" exactly (not "BridgeAbutments" etc.)
                if (!(nm == "Bridge" || (nm.StartsWith("Bridge") && nm.Length > 6 && !char.IsLetter(nm[6])))) continue;
                var r = mf.GetComponent<MeshRenderer>(); var c = mf.GetComponent<MeshCollider>();
                if (r == null || !r.enabled || c == null || !c.enabled) continue;
                float len = Mathf.Max(r.bounds.size.x, r.bounds.size.z);
                if (bridgeR == null || len > Mathf.Max(bridgeR.bounds.size.x, bridgeR.bounds.size.z)) { bridgeR = r; bridgeC = c; }
            }
            if (bridgeR == null) { Debug.Log("[Madusha] BridgeGap: no bridge mesh found - leaving the bridge as it is."); yield break; }

            // ---- measure the real deck ----
            var B = bridgeR.bounds;
            float refY = float.NaN;                                     // the team's walkable deck top = where people walk
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name == "WalkableBridgeDeck") { var bc = t.GetComponent<Collider>(); if (bc != null && bc.enabled && bc.bounds.Intersects(B)) refY = bc.bounds.max.y; }
            bool alongZ = B.size.z >= B.size.x;
            var axis = alongZ ? Vector3.forward : Vector3.right; var lat = alongZ ? Vector3.right : Vector3.forward;
            float a0 = alongZ ? B.min.z : B.min.x, a1 = alongZ ? B.max.z : B.max.x;
            var c0 = new Vector3(B.center.x, 0f, B.center.z);
            float top = B.max.y + 3f, depth = B.size.y + 6f;
            float? Hit(Vector3 xz)
            {
                if (bridgeC.Raycast(new Ray(new Vector3(xz.x, top, xz.z), Vector3.down), out var h, depth)) return h.point.y;
                return null;
            }
            var along = new List<float>(); var height = new List<float>();
            for (int i = 0; i <= Samples; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)Samples);
                var p = c0 + axis * (a - Vector3.Dot(c0, axis));
                // the deck is the bridge surface nearest the walking height (not a rail above it or an anchor below it)
                float? best = null;
                foreach (var h in Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, depth, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider != bridgeC) continue;
                    if (float.IsNaN(refY)) { if (best == null || h.point.y < best) best = h.point.y; }
                    else if (Mathf.Abs(h.point.y - refY) < 0.9f && (best == null || Mathf.Abs(h.point.y - refY) < Mathf.Abs(best.Value - refY))) best = h.point.y;
                }
                if (best == null) continue;
                // no cliffs: a deck sample that jumps far from the previous one is an anchor or post, not deck
                if (height.Count > 0 && Mathf.Abs(best.Value - height[height.Count - 1]) > 0.35f) continue;
                along.Add(a); height.Add(best.Value);
            }
            if (along.Count < 6 && !float.IsNaN(refY))
            {
                // the reference height didn't match this bridge: measure again without it (lowest surface on the centre line)
                along.Clear(); height.Clear();
                for (int i = 0; i <= Samples; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)Samples);
                    var p = c0 + axis * (a - Vector3.Dot(c0, axis));
                    float? low = null;
                    foreach (var h in Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, depth, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                        if (h.collider == bridgeC && (low == null || h.point.y < low)) low = h.point.y;
                    if (low == null) continue;
                    if (height.Count > 0 && Mathf.Abs(low.Value - height[height.Count - 1]) > 0.35f) continue;
                    along.Add(a); height.Add(low.Value);
                }
            }
            if (along.Count < 6) { Debug.Log($"[Madusha] BridgeGap: couldn't measure the bridge deck (refY {refY}, bounds {B})."); yield break; }
            float s0 = along[0], s1 = along[along.Count - 1];
            // width: from the middle, step sideways while the deck stays at the same height
            float midA = (s0 + s1) * 0.5f, midH = HeightAt(along, height, midA), half = 0.6f;
            var mid = c0 + axis * (midA - Vector3.Dot(c0, axis));
            for (float w = 0.1f; w <= 2.6f; w += 0.05f)
            {
                var l = Hit(mid + lat * w); var r = Hit(mid - lat * w);
                if (l == null || r == null || Mathf.Abs(l.Value - midH) > 0.2f || Mathf.Abs(r.Value - midH) > 0.2f) break;
                half = w;
            }
            half = Mathf.Clamp(half, 0.55f, 1.4f);

            // ---- take the old bridge out of play (this session only) ----
            bridgeR.enabled = false; bridgeC.enabled = false;
            var modelRoot = bridgeR.transform.parent != null ? bridgeR.transform.parent : bridgeR.transform;
            foreach (var mf in modelRoot.GetComponentsInChildren<MeshFilter>())
            {
                var nm = mf.sharedMesh != null ? mf.sharedMesh.name : "";
                if (!nm.StartsWith("Bucket") && !nm.StartsWith("Water")) continue;     // the old model's bucket hung off the bridge
                var r2 = mf.GetComponent<Renderer>(); if (r2) r2.enabled = false;
                var c2 = mf.GetComponent<Collider>(); if (c2) c2.enabled = false;
            }
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name == "WalkableBridgeDeck") { var bc = t.GetComponent<Collider>(); if (bc != null) bc.enabled = false; }

            // ---- rebuild ----
            _wood = StoryFX.Lit(new Color(0.42f, 0.3f, 0.19f)); _woodDark = StoryFX.Lit(new Color(0.27f, 0.19f, 0.12f)); _rope = StoryFX.Lit(new Color(0.5f, 0.42f, 0.28f));
            foreach (var m in new[] { _wood, _woodDark, _rope }) if (m != null) m.SetFloat("_Smoothness", 0.12f);
            var root = new GameObject("BrokenRopeBridge").transform;
            Vector3 At(float a, float side = 0f, float up = 0f)
            {
                var p = c0 + axis * (a - Vector3.Dot(c0, axis)) + lat * side;
                p.y = HeightAt(along, height, a) + up; return p;
            }
            // the gap sits a little past the middle, seen from the side you arrive at
            float spawnA = 0f; var fpc = FindAnyObjectByType<Gamora.Player.FirstPersonController>();
            if (fpc != null) spawnA = Vector3.Dot(fpc.transform.position, axis);
            bool startLow = Mathf.Abs(spawnA - s0) < Mathf.Abs(spawnA - s1);
            float g0 = Mathf.Lerp(s0, s1, startLow ? 0.52f : 0.48f) - GapLength * 0.5f, g1 = g0 + GapLength;

            // planks
            int n = 0;
            for (float a = s0 + PlankStep * 0.5f; a < s1; a += PlankStep, n++)
            {
                if (a + PlankDepth * 0.5f > g0 && a - PlankDepth * 0.5f < g1) continue;
                float nearGap = Mathf.Min(Mathf.Abs(a - g0), Mathf.Abs(a - g1));
                var plank = Box(root, "BridgePlank", At(a, Random.Range(-0.03f, 0.03f), -PlankThick * 0.5f),
                    Slope(along, height, a, axis) * Quaternion.Euler(Random.Range(-1.5f, 1.5f), Random.Range(-2.5f, 2.5f), Random.Range(-1.5f, 1.5f)),
                    new Vector3(half * 2f * Random.Range(0.94f, 1.02f), PlankThick, PlankDepth * Random.Range(0.85f, 1f)), (n % 5 == 0 || nearGap < 0.8f) ? _woodDark : _wood, alongZ);
                if (nearGap < 0.7f) plank.transform.rotation *= Quaternion.Euler(Random.Range(-6f, 6f), 0f, Random.Range(-5f, 5f));   // loose near the break
            }
            // broken boards hanging into the gap from both edges, and splinters
            foreach (var (edge, dir) in new[] { (g0, 1f), (g1, -1f) })
            {
                for (int k = 0; k < 2; k++)
                {
                    // a snapped board still nailed at the edge, swinging down into the drop
                    float side = (k == 0 ? -0.4f : 0.35f) * half;
                    var hinge = At(edge, side, -PlankThick);
                    float len = Random.Range(0.55f, 0.9f);
                    var d = (axis * dir * Random.Range(0.2f, 0.5f) + Vector3.down + lat * Random.Range(-0.2f, 0.2f)).normalized;
                    var go = Box(root, "BrokenPlank", hinge + d * len * 0.5f, Quaternion.LookRotation(d, axis * dir),
                        new Vector3(half * Random.Range(0.7f, 0.95f), PlankThick, len), _woodDark, alongZ);
                    go.transform.rotation *= Quaternion.Euler(0f, 0f, Random.Range(-8f, 8f));
                }
                for (int k = 0; k < 3; k++)
                {
                    var p = At(edge + dir * Random.Range(0.02f, 0.12f), Random.Range(-half, half) * 0.9f, 0.01f);
                    Box(root, "Splinter", p, Slope(along, height, edge, axis) * Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-10f, 10f)),
                        new Vector3(0.04f, 0.03f, Random.Range(0.18f, 0.35f)), _woodDark, alongZ, collide: false);
                }
            }
            // rope rails (top and bottom), hangers every metre, end posts
            for (int s = -1; s <= 1; s += 2)
            {
                Rope(root, a => At(a, s * (half + 0.05f), 1.0f), s0, s1, 0.035f);
                Rope(root, a => At(a, s * (half + 0.03f), 0.04f), s0, g0 + 0.25f, 0.03f);
                Rope(root, a => At(a, s * (half + 0.03f), 0.04f), g1 - 0.25f, s1, 0.03f);
                // the cut lower rope dangles into the gap
                Segment(root, At(g0 + 0.25f, s * (half + 0.03f), 0.04f), At(g0 + 0.5f, s * (half + 0.06f), -0.9f), 0.03f);
                Segment(root, At(g1 - 0.25f, s * (half + 0.03f), 0.04f), At(g1 - 0.55f, s * (half + 0.06f), -0.7f), 0.03f);
                for (float a = s0; a <= s1 + 0.01f; a += 1.0f)
                {
                    if (a > g0 + 0.2f && a < g1 - 0.2f) continue;
                    Segment(root, At(a, s * (half + 0.05f), 1.0f), At(a, s * (half + 0.03f), 0.04f), 0.02f);
                }
                foreach (var end in new[] { s0, s1 })
                {
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder); post.name = "BridgePost"; post.transform.SetParent(root, true);
                    post.transform.position = At(end, s * (half + 0.12f), 0.35f); post.transform.localScale = new Vector3(0.16f, 0.85f, 0.16f);
                    if (_woodDark != null) post.GetComponent<Renderer>().sharedMaterial = _woodDark;
                    Destroy(post.GetComponent<Collider>());                                 // can't jump up and perch on a post
                }
            }
            // walkable surface (one collider per run of planks, following the sag) and side walls
            Walk(root, along, height, axis, lat, c0, s0, g0, half);
            Walk(root, along, height, axis, lat, c0, g1, s1, half);
            for (int s = -1; s <= 1; s += 2)
                for (float a = s0; a < s1; a += 1.5f)
                {
                    float b = Mathf.Min(a + 1.5f, s1);
                    var w = new GameObject("BridgeSideWall"); w.transform.SetParent(root, true);
                    var p0 = At(a, s * (half + 0.12f), 3.5f); var p1 = At(b, s * (half + 0.12f), 3.5f);
                    w.transform.SetPositionAndRotation((p0 + p1) * 0.5f, Quaternion.LookRotation(p1 - p0));
                    var col = w.AddComponent<BoxCollider>(); col.size = new Vector3(0.15f, 7.5f, (p1 - p0).magnitude + 0.05f);   // too tall to land on top of
                }

            var deck = new Bounds(At(s0), Vector3.zero); deck.Encapsulate(At(s1, half)); deck.Encapsulate(At(s1, -half)); deck.Encapsulate(At(s0, half)); deck.Encapsulate(At(s0, -half));
            deck.Expand(new Vector3(0f, 0.2f, 0f));
            Deck = deck; Ready = true;
            Debug.Log($"[Madusha] BridgeGap: bridge rebuilt ({s1 - s0:0.0} m, {half * 2f:0.0} m wide), gap {g0:0.0}..{g1:0.0}");
        }

        void Walk(Transform root, List<float> along, List<float> height, Vector3 axis, Vector3 lat, Vector3 c0, float from, float to, float half)
        {
            for (float a = from; a < to - 0.01f; a += 1f)
            {
                float b = Mathf.Min(a + 1f, to);
                Vector3 P(float x) { var p = c0 + axis * (x - Vector3.Dot(c0, axis)); p.y = HeightAt(along, height, x); return p; }
                var p0 = P(a); var p1 = P(b);
                var g = new GameObject("BridgePlankDeck"); g.transform.SetParent(root, true);          // "Bridge" in the name keeps the team's wooden footsteps
                g.transform.SetPositionAndRotation((p0 + p1) * 0.5f - Vector3.up * 0.06f, Quaternion.LookRotation(p1 - p0));
                var col = g.AddComponent<BoxCollider>(); col.size = new Vector3(half * 2f, 0.12f, (p1 - p0).magnitude);
            }
        }

        static float HeightAt(List<float> along, List<float> height, float a)
        {
            if (a <= along[0]) return height[0];
            for (int i = 1; i < along.Count; i++)
                if (a <= along[i]) return Mathf.Lerp(height[i - 1], height[i], Mathf.InverseLerp(along[i - 1], along[i], a));
            return height[height.Count - 1];
        }

        static Quaternion Slope(List<float> along, List<float> height, float a, Vector3 axis)
        {
            float dy = HeightAt(along, height, a + 0.3f) - HeightAt(along, height, a - 0.3f);
            var fwd = (axis * 0.6f + Vector3.up * dy).normalized;
            return Quaternion.LookRotation(fwd, Vector3.up);
        }

        GameObject Box(Transform root, string name, Vector3 at, Quaternion rot, Vector3 size, Material m, bool alongZ, bool collide = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.transform.SetParent(root, true);
            if (!collide) Destroy(g.GetComponent<Collider>());
            g.transform.SetPositionAndRotation(at, rot); g.transform.localScale = size;
            if (m != null) g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        void Rope(Transform root, System.Func<float, Vector3> path, float from, float to, float r)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt((to - from) / 0.6f));
            var prev = path(from);
            for (int i = 1; i <= steps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)steps);
                var p = path(a);
                Segment(root, prev, p, r); prev = p;
            }
        }

        void Segment(Transform root, Vector3 a, Vector3 b, float r)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = "BridgeRope"; Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root, true);
            var d = b - a; if (d.sqrMagnitude < 0.0001f) { Destroy(g); return; }
            g.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d.normalized));
            g.transform.localScale = new Vector3(r * 2f, d.magnitude * 0.5f, r * 2f);
            if (_rope != null) { var rr = g.GetComponent<Renderer>(); rr.sharedMaterial = _rope; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }
    }
}
