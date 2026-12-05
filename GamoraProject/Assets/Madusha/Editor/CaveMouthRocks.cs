using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Cover Cave Mouth With Rocks
    /// Surrounds the cave opening with boulders (sides + overhang) so the tunnel's edge
    /// and the jagged terrain holes are hidden. Re-run to get a new random layout.
    /// Tweak the numbers below if rocks block the path or leave gaps.
    /// </summary>
    public static class CaveMouthRocks
    {
        const string GroupName = "CaveMouth_Rocks";
        const string RockMatPath = "Assets/Madusha/Materials/Mat_Cave_Rock.mat";
        static readonly string[] RockPaths =
        {
            "Assets/Madusha/Models/Cave/CaveRock_A.fbx",
            "Assets/Madusha/Models/Cave/CaveRock_B.fbx",
            "Assets/Madusha/Models/Cave/CaveRock_C.fbx",
        };

        const float TunnelHalfWidth = 3f;   // same as the cave builder
        const float TunnelHeight = 4.5f;    // same as the cave builder
        const float CoverFrom = -0.5f;      // metres along the tunnel from CaveEntrance
        const float CoverTo = 7.5f;         // terrain holes go to ~7 m
        const float Step = 1.8f;            // spacing between rocks along the tunnel

        [MenuItem("Gamora/Madusha/Cover Cave Mouth With Rocks")]
        public static void Build()
        {
            var entrance = GameObject.Find("CaveEntrance");
            var cave = GameObject.Find("Cave");
            if (entrance == null || cave == null)
            {
                EditorUtility.DisplayDialog("Cave Mouth Rocks", "Open the Jungle scene first (needs Cave and CaveEntrance).", "OK");
                return;
            }
            var old = GameObject.Find(GroupName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var rocks = new GameObject[RockPaths.Length];
            for (int i = 0; i < RockPaths.Length; i++) rocks[i] = AssetDatabase.LoadAssetAtPath<GameObject>(RockPaths[i]);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RockMatPath);

            var group = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(group, "Cave Mouth Rocks");
            group.isStatic = true;

            Vector3 fwd = cave.transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 start = entrance.transform.position - Vector3.up * 0.05f;
            var rng = new System.Random(1234);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            for (float along = CoverFrom; along <= CoverTo; along += Step)
            {
                Vector3 c = start + fwd * along;
                // the front rocks are bigger to frame the opening
                float front = Mathf.Clamp01(1f - (along - CoverFrom) / 3f);
                for (int side = -1; side <= 1; side += 2)
                {
                    // low wall boulder: sits just outside the tunnel wall, buried a bit
                    Place(rocks[0], mat, group, rng,
                        c + right * side * (TunnelHalfWidth + R(0.9f, 1.3f)) + Vector3.up * R(-0.6f, -0.2f),
                        R(1.0f, 1.3f) + front * 0.4f);
                    // upper shoulder boulder: covers the gap where the arch meets the hill
                    Place(rocks[along < 2f ? 1 : 0], mat, group, rng,
                        c + right * side * (TunnelHalfWidth + R(0.4f, 0.8f)) + Vector3.up * (TunnelHeight * 0.6f + R(0f, 0.6f)),
                        R(0.8f, 1.0f) + front * 0.2f);
                }
                // overhang across the top
                Place(rocks[2], mat, group, rng,
                    c + right * R(-0.8f, 0.8f) + Vector3.up * (TunnelHeight + R(0.2f, 0.8f)),
                    R(0.8f, 1.0f) + front * 0.3f);
            }
            Selection.activeGameObject = group;
            SceneView.lastActiveSceneView?.FrameSelected();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(group.scene);
        }

        static void Place(GameObject prefab, Material mat, GameObject parent, System.Random rng, Vector3 pos, float scale)
        {
            if (prefab == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            Undo.RegisterCreatedObjectUndo(go, "Cave Mouth Rocks");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f - 10f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (mat != null) mr.sharedMaterial = mat;
                if (mr.GetComponent<MeshCollider>() == null)
                    mr.gameObject.AddComponent<MeshCollider>().sharedMesh = mr.GetComponent<MeshFilter>().sharedMesh;
            }
            go.isStatic = true;
        }
    }
}
