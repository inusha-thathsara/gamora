using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Build Food Models
    /// Makes nicer low-poly BERRIES (3 sprigs of red + dark berries on stems with leaves) and a COCONUT
    /// (ridged hairy husk with the 3 "eyes", plus a cracked half showing the white flesh), as prefabs in
    /// Assets/Madusha/Models/Food/. Pivot is on the ground, so they sit nicely where they're placed.
    /// </summary>
    public static class FoodModelBuilder
    {
        public const string Folder = "Assets/Madusha/Models/Food";
        public const string BerriesPrefab = Folder + "/Food_Berries.prefab";
        public const string CoconutPrefab = Folder + "/Food_Coconut.prefab";
        public const string BatteryPrefab = Folder + "/Item_Battery.prefab";

        [MenuItem("Gamora/Madusha/Build Food Models")]
        public static void Build()
        {
            MadushaEditorUtil.EnsureFolder(Folder + "/Meshes");
            BuildBerries();
            BuildCoconut();
            BuildBattery();
            AssetDatabase.SaveAssets();
            Debug.Log("Food models built: " + BerriesPrefab + ", " + CoconutPrefab);
        }

        /// <summary>Builds the prefabs only if they don't exist yet.</summary>
        public static void EnsureBuilt()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BerriesPrefab) == null || AssetDatabase.LoadAssetAtPath<GameObject>(CoconutPrefab) == null
                || AssetDatabase.LoadAssetAtPath<GameObject>(BatteryPrefab) == null) Build();
        }

        // ================= berries =================
        static void BuildBerries()
        {
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var red = new Tris(); var dark = new Tris(); var stems = new Tris(); var leaves = new Tris();
            var baseP = new Vector3(0, 0.02f, 0);
            float[] angles = { 20f, 145f, 265f };
            for (int s = 0; s < 3; s++)
            {
                float a = angles[s] * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var mid = baseP + dir * 0.07f + Vector3.up * 0.06f;
                var tip = baseP + dir * 0.13f + Vector3.up * 0.075f;
                stems.Cylinder(baseP, mid, 0.008f, 0.006f, 5);
                stems.Cylinder(mid, tip, 0.006f, 0.004f, 5);
                // a bunch of berries hanging around the tip
                int n = 7;
                for (int i = 0; i < n; i++)
                {
                    float r = R(0.03f, 0.04f);
                    var off = i == 0 ? Vector3.zero : Quaternion.Euler(0, i * (360f / (n - 1)) + R(-15, 15), 0) * new Vector3(0.045f, 0, 0);
                    var c = tip + off + Vector3.down * R(0.015f, 0.04f);
                    c.y = Mathf.Max(c.y, r);                                   // never through the ground
                    var target = (s == 0 || (s == 2 && i % 2 == 0)) ? red : dark;
                    target.Sphere(c, Vector3.one * r, 8, 6, null);
                    stems.Cylinder(tip, c + Vector3.up * r * 0.8f, 0.0025f, 0.0025f, 3);   // tiny stalk
                }
                // leaf between this sprig and the next
                float la = (angles[s] + 60f) * Mathf.Deg2Rad;
                leaves.Leaf(baseP + Vector3.up * 0.005f, new Vector3(Mathf.Cos(la), 0.18f, Mathf.Sin(la)), 0.14f, 0.055f);
                leaves.Leaf(mid, new Vector3(Mathf.Cos(la + 0.6f), 0.5f, Mathf.Sin(la + 0.6f)), 0.08f, 0.035f);
            }
            SavePrefab(BerriesPrefab, "Berries",
                ("BerriesRed", red, MadushaEditorUtil.Lit("Mat_FoodBerryRed", new Color(0.7f, 0.05f, 0.09f), 0.75f)),
                ("BerriesDark", dark, MadushaEditorUtil.Lit("Mat_FoodBerryDark", new Color(0.22f, 0.04f, 0.2f), 0.75f)),
                ("Stems", stems, MadushaEditorUtil.Lit("Mat_FoodStem", new Color(0.3f, 0.22f, 0.1f), 0.2f)),
                ("Leaves", leaves, MadushaEditorUtil.Lit("Mat_FoodLeaf", new Color(0.17f, 0.42f, 0.12f), 0.3f)));
        }

        // ================= coconut =================
        static void BuildCoconut()
        {
            var husk = new Tris(); var eyes = new Tris(); var flesh = new Tris();
            // whole coconut lying on its side (long axis = Z), 3 ridges + hairy fibres
            var radii = new Vector3(0.12f, 0.115f, 0.15f);
            var c = new Vector3(0, radii.y * 0.93f, 0);
            Func<Vector3, float> shape = d =>
            {
                float phi = Mathf.Atan2(d.y, d.x);
                float ridge = 0.055f * Mathf.Cos(3f * phi) * (1f - Mathf.Abs(d.z));
                float fibre = 0.018f * Mathf.Sin(phi * 23f + d.z * 9f) + 0.012f * Mathf.Sin(phi * 41f - d.z * 17f);
                float point = d.z > 0.75f ? (d.z - 0.75f) * 0.25f : 0f;          // slightly pointed front end
                return 1f + ridge + fibre + point;
            };
            husk.SphereZ(c, radii, 16, 12, shape);
            // the three "eyes" at the front end
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad + 0.4f;
                var d = new Vector3(Mathf.Cos(a) * 0.3f, Mathf.Sin(a) * 0.3f, 0.95f).normalized;
                var p = c + Vector3.Scale(d, radii) * shape(d) * 0.99f;
                eyes.Sphere(p, Vector3.one * 0.014f, 6, 4, null);
            }
            // cracked half, cut side up, next to it
            var hc = new Vector3(0.27f, 0.1f, 0.06f); var hr = new Vector3(0.11f, 0.1f, 0.12f);
            husk.HalfShell(hc, hr, 16, 6, false);                 // outer hairy shell (bottom half)
            flesh.HalfShell(hc, hr * 0.8f, 16, 6, true);           // white flesh inside (faces inward)
            flesh.Ring(hc, hr * 0.8f, hr, 16);                     // flat rim between them
            SavePrefab(CoconutPrefab, "Coconut",
                ("Husk", husk, MadushaEditorUtil.Lit("Mat_CoconutHusk", new Color(0.38f, 0.24f, 0.12f), 0.1f)),
                ("Eyes", eyes, MadushaEditorUtil.Lit("Mat_CoconutEye", new Color(0.09f, 0.05f, 0.03f), 0.3f)),
                ("Flesh", flesh, MadushaEditorUtil.Lit("Mat_CoconutFlesh", new Color(0.96f, 0.94f, 0.88f), 0.35f)));
        }

        // ================= torch battery =================
        static void BuildBattery()
        {
            var body = new Tris(); var label = new Tris(); var metal = new Tris();
            const float r = 0.03f, len = 0.14f; const int sides = 12;
            var a = new Vector3(-len / 2, r, 0); var b = new Vector3(len / 2, r, 0);          // lying on its side along X
            body.Cylinder(a, b, r, r, sides);
            body.Cap(a, Vector3.left, r, sides);
            label.Cylinder(new Vector3(-len * 0.22f, r, 0), new Vector3(len * 0.22f, r, 0), r * 1.03f, r * 1.03f, sides);   // orange band
            var tip = b + Vector3.right * 0.008f;
            metal.Cylinder(b, tip, r * 0.95f, r * 0.95f, sides); metal.Cap(tip, Vector3.right, r * 0.95f, sides);
            var nub = tip + Vector3.right * 0.01f;
            metal.Cylinder(tip, nub, r * 0.35f, r * 0.35f, 8); metal.Cap(nub, Vector3.right, r * 0.35f, 8);   // the + end
            SavePrefab(BatteryPrefab, "Battery",
                ("Body", body, MadushaEditorUtil.Lit("Mat_BatteryBody", new Color(0.07f, 0.07f, 0.08f), 0.6f)),
                ("Label", label, MadushaEditorUtil.Lit("Mat_BatteryLabel", new Color(0.95f, 0.55f, 0.08f), 0.5f)),
                ("Metal", metal, MadushaEditorUtil.Lit("Mat_BatteryMetal", new Color(0.78f, 0.78f, 0.8f), 0.85f)));
        }

        // ================= saving =================
        static void SavePrefab(string path, string rootName, params (string name, Tris tris, Material mat)[] parts)
        {
            var root = new GameObject(rootName);
            try
            {
                foreach (var part in parts)
                {
                    var mesh = MadushaEditorUtil.SaveMeshAsset(part.tris.ToMesh(rootName + "_" + part.name), $"{Folder}/Meshes/{rootName}_{part.name}.asset");
                    var g = new GameObject(part.name); g.transform.SetParent(root.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    g.AddComponent<MeshRenderer>().sharedMaterial = part.mat;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>Collects triangles; flat-shaded (low-poly look) when turned into a mesh.</summary>
        class Tris
        {
            readonly List<Vector3> _v = new();

            public void Tri(Vector3 a, Vector3 b, Vector3 c) { _v.Add(a); _v.Add(b); _v.Add(c); }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }

            /// <summary>UV sphere around the Y axis. shape(dir) scales the radius per direction.</summary>
            public void Sphere(Vector3 c, Vector3 r, int seg, int rings, Func<Vector3, float> shape)
            {
                Vector3 P(int i, int j)
                {
                    float th = Mathf.PI * j / rings, ph = 2f * Mathf.PI * i / seg;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    return c + Vector3.Scale(d, r) * (shape != null ? shape(d) : 1f);
                }
                for (int j = 0; j < rings; j++)
                    for (int i = 0; i < seg; i++)
                        Quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
            }

            /// <summary>UV sphere around the Z axis (for the long coconut).</summary>
            public void SphereZ(Vector3 c, Vector3 r, int seg, int rings, Func<Vector3, float> shape)
            {
                Vector3 P(int i, int j)
                {
                    float th = Mathf.PI * j / rings, ph = 2f * Mathf.PI * i / seg;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th));
                    return c + Vector3.Scale(d, r) * (shape != null ? shape(d) : 1f);
                }
                for (int j = 0; j < rings; j++)
                    for (int i = 0; i < seg; i++)
                        Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j));
            }

            /// <summary>Bottom half of an ellipsoid (a bowl). inward = faces point inside (for the flesh).</summary>
            public void HalfShell(Vector3 c, Vector3 r, int seg, int rings, bool inward)
            {
                Vector3 P(int i, int j)
                {
                    float th = Mathf.PI * 0.5f + Mathf.PI * 0.5f * j / rings, ph = 2f * Mathf.PI * i / seg;
                    float hair = inward ? 1f : 1f + 0.03f * Mathf.Sin(ph * 19f + th * 7f);
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    return c + Vector3.Scale(d, r) * hair;
                }
                for (int j = 0; j < rings; j++)
                    for (int i = 0; i < seg; i++)
                    {
                        if (inward) Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j));
                        else Quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
                    }
            }

            /// <summary>Flat ring (facing up) between two ellipses at the centre height.</summary>
            public void Ring(Vector3 c, Vector3 inner, Vector3 outer, int seg)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = 2f * Mathf.PI * i / seg, a1 = 2f * Mathf.PI * (i + 1) / seg;
                    Vector3 E(Vector3 r, float a) => c + new Vector3(Mathf.Cos(a) * r.x, 0, Mathf.Sin(a) * r.z);
                    Quad(E(inner, a0), E(inner, a1), E(outer, a1), E(outer, a0));
                }
            }

            public void Cylinder(Vector3 a, Vector3 b, float ra, float rb, int sides)
            {
                var axis = (b - a).normalized;
                var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var w = Vector3.Cross(axis, u);
                for (int i = 0; i < sides; i++)
                {
                    float t0 = 2f * Mathf.PI * i / sides, t1 = 2f * Mathf.PI * (i + 1) / sides;
                    var d0 = u * Mathf.Cos(t0) + w * Mathf.Sin(t0); var d1 = u * Mathf.Cos(t1) + w * Mathf.Sin(t1);
                    Quad(a + d0 * ra, a + d1 * ra, b + d1 * rb, b + d0 * rb);
                }
            }

            /// <summary>Flat round cap facing `normal` (closes a cylinder end).</summary>
            public void Cap(Vector3 c, Vector3 normal, float radius, int sides)
            {
                normal.Normalize();
                var u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var w = Vector3.Cross(normal, u);
                for (int i = 0; i < sides; i++)
                {
                    float t0 = 2f * Mathf.PI * i / sides, t1 = 2f * Mathf.PI * (i + 1) / sides;
                    var p0 = c + (u * Mathf.Cos(t0) + w * Mathf.Sin(t0)) * radius;
                    var p1 = c + (u * Mathf.Cos(t1) + w * Mathf.Sin(t1)) * radius;
                    Tri(c, p0, p1); Tri(c, p1, p0);   // both sides, so it is never invisible
                }
            }

            /// <summary>Simple pointed leaf (both sides visible), slightly folded along the middle.</summary>
            public void Leaf(Vector3 root, Vector3 dir, float length, float width)
            {
                dir.Normalize();
                var side = Vector3.Cross(Vector3.up, dir); if (side.sqrMagnitude < 0.001f) side = Vector3.right; side.Normalize();
                var up = Vector3.Cross(dir, side);
                var tip = root + dir * length;
                var mid = root + dir * length * 0.45f + up * length * 0.06f;
                var l = root + dir * length * 0.4f + side * width * 0.5f;
                var r = root + dir * length * 0.4f - side * width * 0.5f;
                Tri(root, l, mid); Tri(mid, l, tip); Tri(root, mid, r); Tri(mid, tip, r);
                Tri(root, mid, l); Tri(mid, tip, l); Tri(root, r, mid); Tri(mid, r, tip);   // back side
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                var idx = new int[_v.Count];
                for (int i = 0; i < idx.Length; i++) idx[i] = i;
                m.SetVertices(_v);
                m.SetTriangles(idx, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
