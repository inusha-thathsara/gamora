using UnityEngine;

namespace Gamora.World
{
    /// <summary>
    /// Builds and animates a flat-shaded low-poly ocean surface stretching to the horizon.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class OceanWaveAnimator : MonoBehaviour
    {
        [SerializeField] int gridX = 44;
        [SerializeField] int gridZ = 44;
        [SerializeField] float sizeX = 480f;
        [SerializeField] float sizeZ = 480f;
        [SerializeField] float waveHeight = 0.24f;
        [SerializeField] float waveSpeed = 1.15f;

        Mesh _mesh;
        Vector3[] _baseVerts;
        Vector3[] _verts;

        void Awake() => BuildMeshIfNeeded();

        public void BuildMeshIfNeeded()
        {
            var mf = GetComponent<MeshFilter>();
            if (_mesh != null && mf.sharedMesh == _mesh) return;

            int quadCount = gridX * gridZ;
            int vertCount = quadCount * 6; // Unshared vertices for crisp flat-shaded facets
            _baseVerts = new Vector3[vertCount];
            _verts = new Vector3[vertCount];
            var tris = new int[vertCount];
            var uvs = new Vector2[vertCount];

            int idx = 0;
            for (int z = 0; z < gridZ; z++)
            {
                float z0 = ((float)z / gridZ - 0.5f) * sizeZ;
                float z1 = ((float)(z + 1) / gridZ - 0.5f) * sizeZ;
                for (int x = 0; x < gridX; x++)
                {
                    float x0 = ((float)x / gridX - 0.5f) * sizeX;
                    float x1 = ((float)(x + 1) / gridX - 0.5f) * sizeX;

                    Vector3 v00 = new(x0, 0f, z0);
                    Vector3 v10 = new(x1, 0f, z0);
                    Vector3 v01 = new(x0, 0f, z1);
                    Vector3 v11 = new(x1, 0f, z1);

                    // Tri 1
                    _baseVerts[idx] = v00; _baseVerts[idx + 1] = v01; _baseVerts[idx + 2] = v11;
                    // Tri 2
                    _baseVerts[idx + 3] = v00; _baseVerts[idx + 4] = v11; _baseVerts[idx + 5] = v10;

                    for (int k = 0; k < 6; k++)
                    {
                        _verts[idx + k] = _baseVerts[idx + k];
                        tris[idx + k] = idx + k;
                        uvs[idx + k] = new Vector2((_baseVerts[idx + k].x / sizeX) + 0.5f, (_baseVerts[idx + k].z / sizeZ) + 0.5f);
                    }
                    idx += 6;
                }
            }

            _mesh = new Mesh { name = "LowPolyOceanMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _mesh.vertices = _verts;
            _mesh.triangles = tris;
            _mesh.uv = uvs;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
            mf.sharedMesh = _mesh;
        }

        void Update()
        {
            if (_mesh == null || _baseVerts == null) return;
            float t = Time.time * waveSpeed;
            for (int i = 0; i < _baseVerts.Length; i++)
            {
                Vector3 b = _baseVerts[i];
                float y = Mathf.Sin(b.x * 0.14f + t) * Mathf.Cos(b.z * 0.12f + t * 0.8f) * waveHeight
                        + Mathf.Sin((b.x + b.z) * 0.08f - t * 1.2f) * (waveHeight * 0.5f);
                _verts[i] = new Vector3(b.x, y, b.z);
            }
            _mesh.vertices = _verts;
            _mesh.RecalculateNormals();
        }
    }
}
