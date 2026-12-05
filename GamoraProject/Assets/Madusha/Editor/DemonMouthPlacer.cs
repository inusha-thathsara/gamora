using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Place Demon Mouth
    /// Puts CaveMouth_Demon over the cave entrance (lined up with the tunnel, face toward the path),
    /// adds a Mesh Collider and two red eye lights. Safe to run again: it replaces the old one.
    /// </summary>
    public static class DemonMouthPlacer
    {
        const string ModelPath = "Assets/Madusha/Models/Cave/CaveMouth_Demon.fbx";
        const string InstanceName = "CaveMouth_Demon";
        // how far inside the hill (from the CaveEntrance marker) the arch sits
        const float AlongTunnel = 5.8f;   // face sits flat on the mountain (~3.4 m), body goes into the hill
        // stretch the arch back into the hill so it covers the whole terrain hole (~7 m deep)
        const float DepthScale = 1.4f;
        // make the whole face bigger so the tunnel opening sits fully inside the mouth
        const float SizeScale = 0.85f;  // mouth opening ~5.8 m wide x 4.4 m tall: just inside the 6 m x 4.5 m tunnel, so no gap
        const float SinkIntoGround = 0.25f;
        const string PlugName = "CaveMouth_FloorPlug";
        const string RockMatPath = "Assets/Madusha/Materials/Mat_Cave_Rock.mat";

        [MenuItem("Gamora/Madusha/Place Demon Mouth")]
        public static void Place()
        {
            var entrance = GameObject.Find("CaveEntrance");
            var cave = GameObject.Find("Cave");
            if (entrance == null || cave == null)
            {
                EditorUtility.DisplayDialog("Place Demon Mouth", "Open the Jungle scene first (needs the Cave and CaveEntrance objects).", "OK");
                return;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                EditorUtility.DisplayDialog("Place Demon Mouth", "Model not found at " + ModelPath, "OK");
                return;
            }

            var old = GameObject.Find(InstanceName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var oldRocks = GameObject.Find("CaveMouth_Rocks");
            if (oldRocks != null) Undo.DestroyObjectImmediate(oldRocks);
            var oldPlug = GameObject.Find(PlugName);
            if (oldPlug != null) Undo.DestroyObjectImmediate(oldPlug);

            // tunnel runs along the Cave object's forward (+Z) from the entrance marker
            Vector3 inward = cave.transform.forward; inward.y = 0f; inward.Normalize();
            Vector3 pos = entrance.transform.position + inward * AlongTunnel;
            pos.y = entrance.transform.position.y - 0.05f - SinkIntoGround;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            Undo.RegisterCreatedObjectUndo(go, "Place Demon Mouth");
            go.name = InstanceName;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            // find which way the face points: the glowing eyes sit on the front of the mesh
            var mf = go.GetComponentInChildren<MeshFilter>();
            var mr = go.GetComponentInChildren<MeshRenderer>();
            bool foundEyes = false;
            Vector3 eyeWorld = pos;
            if (mf != null && mr != null)
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length && i < mf.sharedMesh.subMeshCount; i++)
                {
                    if (mats[i] != null && mats[i].name.Contains("DemonEye"))
                    {
                        eyeWorld = mf.transform.TransformPoint(mf.sharedMesh.GetSubMesh(i).bounds.center);
                        foundEyes = true;
                    }
                }
            }
            if (foundEyes && mr != null)
            {
                Vector3 faceNow = eyeWorld - mr.bounds.center; faceNow.y = 0f;
                if (faceNow.sqrMagnitude > 0.0001f)
                {
                    float yaw = Vector3.SignedAngle(faceNow.normalized, -inward, Vector3.up);
                    go.transform.Rotate(0f, yaw, 0f, Space.World);
                }
                // recompute eye position after rotating
                for (int i = 0; i < mr.sharedMaterials.Length && i < mf.sharedMesh.subMeshCount; i++)
                    if (mr.sharedMaterials[i] != null && mr.sharedMaterials[i].name.Contains("DemonEye"))
                        eyeWorld = mf.transform.TransformPoint(mf.sharedMesh.GetSubMesh(i).bounds.center);
            }
            else
            {
                Debug.LogWarning("Demon mouth: couldn't find the eye material, so it may face the wrong way. Rotate it 180 on Y if so.");
            }

            // collider so the player can't walk through the rock
            if (mf != null && mf.GetComponent<MeshCollider>() == null)
                Undo.AddComponent<MeshCollider>(mf.gameObject).sharedMesh = mf.sharedMesh;
            go.isStatic = true;

            // two red eye lights, 2.3 m left/right of centre, a little in front of the face
            if (foundEyes)
            {
                Vector3 side = Vector3.Cross(Vector3.up, -inward).normalized;
                for (int s = -1; s <= 1; s += 2)
                {
                    var lightGo = new GameObject(s < 0 ? "DemonEyeLight_L" : "DemonEyeLight_R");
                    Undo.RegisterCreatedObjectUndo(lightGo, "Place Demon Mouth");
                    lightGo.transform.SetParent(go.transform, true);
                    Vector3 centre = new Vector3(pos.x, eyeWorld.y, pos.z);
                    Vector3 front = eyeWorld - centre; front.y = 0f;
                    lightGo.transform.position = centre + front + side * s * 2.3f - inward * 0.8f;
                    var l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.12f, 0.05f);
                    l.range = 3.5f;
                    l.intensity = 2f;
                    l.shadows = LightShadows.None;
                }
            }

            // wrap in a root aligned with the tunnel and stretch only along the tunnel
            var root = new GameObject(InstanceName);
            Undo.RegisterCreatedObjectUndo(root, "Place Demon Mouth");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(-inward, Vector3.up);
            go.name = "DemonMesh";
            Undo.SetTransformParent(go.transform, root.transform, "Place Demon Mouth");
            root.transform.localScale = new Vector3(SizeScale, SizeScale, DepthScale);
            root.isStatic = true;

            // hidden rock slab under the cave mouth: fills the terrain holes so you see rock, not sky,
            // and gives the player a solid floor where the terrain was cut away
            var plug = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(plug, "Place Demon Mouth");
            plug.name = PlugName;
            float floorY = entrance.transform.position.y - 0.05f;
            plug.transform.position = entrance.transform.position + inward * 3.5f + Vector3.up * (floorY - entrance.transform.position.y - 0.58f);
            plug.transform.rotation = Quaternion.LookRotation(inward, Vector3.up);
            plug.transform.localScale = new Vector3(12f, 1f, 11f);   // top sits 8 cm under the floor so it stays hidden under the path
            var rockMat = AssetDatabase.LoadAssetAtPath<Material>(RockMatPath);
            if (rockMat != null) plug.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
            plug.isStatic = true;

            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"Demon mouth placed at {pos}, facing {-inward}. Adjust with the move/rotate tools if needed.");
        }
    }
}
