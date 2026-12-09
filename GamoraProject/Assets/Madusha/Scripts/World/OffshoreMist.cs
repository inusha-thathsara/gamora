using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Madusha
{
    /// <summary>Layered mist beyond the Beach coastline, open on the inland side.</summary>
    public sealed class OffshoreMist : MonoBehaviour
    {
        Mesh _mesh;
        Material _material;

        IEnumerator Start()
        {
            // The shipwreck prologue uses its own offshore camera and storm look.
            while (TryGetComponent<CutsceneDirector>(out _))
                yield return null;

            var ocean = GameObject.Find("LowPolyOcean");
            var shader = Resources.Load<Shader>(MadushaWorldFlow.Folder + "OffshoreMist");
            if (ocean == null || shader == null) yield break;

            var bank = new GameObject("Offshore Mist Bank");
            bank.transform.SetParent(transform, true);
            bank.transform.position = ocean.transform.position;
            _mesh = BuildBank();
            _material = new Material(shader);
            bank.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = bank.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static Mesh BuildBank()
        {
            const int segments = 64;
            const float halfAngle = 125f;
            const float bottom = -35f;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var indices = new List<int>();

            // Draw the dense outer bank first, then the two thinner banks closest to shore.
            AddLayer(242f, 42f, 1f);
            AddLayer(169f, 27f, 0.55f);
            AddLayer(105f, 15f, 0.28f);

            var mesh = new Mesh { name = "Offshore Mist Bank" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            return mesh;

            void AddLayer(float radius, float top, float density)
            {
                int start = vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float u = i / (float)segments;
                    float angle = Mathf.Lerp(-halfAngle, halfAngle, u) * Mathf.Deg2Rad;
                    float x = radius * Mathf.Sin(angle);
                    float z = -radius * Mathf.Cos(angle);
                    vertices.Add(new Vector3(x, bottom, z));
                    vertices.Add(new Vector3(x, top, z));
                    uv.Add(new Vector2(u, 0f));
                    uv.Add(new Vector2(u, 1f));
                    var color = new Color(1f, 1f, 1f, density);
                    colors.Add(color);
                    colors.Add(color);
                    if (i == segments) continue;
                    int v = start + 2 * i;
                    indices.Add(v);
                    indices.Add(v + 1);
                    indices.Add(v + 2);
                    indices.Add(v + 2);
                    indices.Add(v + 1);
                    indices.Add(v + 3);
                }
            }
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
