using UnityEditor;
using UnityEngine;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Place Overgrown Cave Mouth
    /// Puts the mossy rock frame + swaying vine curtain on the mountain at the cave opening.
    /// Removes the old demon face / rock pile, adds the hidden floor plug. Safe to run again.
    /// </summary>
    public static class OvergrownMouthPlacer
    {
        const string FramePath = "Assets/Madusha/Models/Cave/CaveMouth_Overgrown.fbx";
        const string CurtainPath = "Assets/Madusha/Models/Cave/CaveMouth_VineCurtain.fbx";
        const string RockMatPath = "Assets/Madusha/Materials/Mat_Cave_Rock.mat";
        const string RootName = "CaveMouth_Overgrown";
        const string PlugName = "CaveMouth_FloorPlug";

        // same fit as the last demon test: opening just inside the 6 m x 4.5 m tunnel
        const float AlongTunnel = 5.8f;
        const float SizeScale = 0.85f;
        const float DepthScale = 1.4f;
        const float SinkIntoGround = 0.25f;

        [MenuItem("Gamora/Madusha/Place Overgrown Cave Mouth")]
        public static void Place()
        {
            var entrance = GameObject.Find("CaveEntrance");
            var cave = GameObject.Find("Cave");
            var frame = AssetDatabase.LoadAssetAtPath<GameObject>(FramePath);
            var curtain = AssetDatabase.LoadAssetAtPath<GameObject>(CurtainPath);
            if (entrance == null || cave == null || frame == null || curtain == null)
            {
                EditorUtility.DisplayDialog("Overgrown Cave Mouth", "Open the Jungle scene first, and make sure the CaveMouth_Overgrown / CaveMouth_VineCurtain models exist.", "OK");
                return;
            }

            // the sway script needs to edit the vine mesh at runtime
            var imp = AssetImporter.GetAtPath(CurtainPath) as ModelImporter;
            if (imp != null && !imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); curtain = AssetDatabase.LoadAssetAtPath<GameObject>(CurtainPath); }

            foreach (var n in new[] { RootName, "CaveMouth_Demon", "CaveMouth_Rocks", PlugName, "CaveMouth_Backstop" })
            {
                var old = GameObject.Find(n);
                if (old != null) Undo.DestroyObjectImmediate(old);
            }

            Vector3 inward = cave.transform.forward; inward.y = 0f; inward.Normalize();
            Vector3 pos = entrance.transform.position + inward * AlongTunnel;
            pos.y = entrance.transform.position.y - 0.05f - SinkIntoGround;

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Place Overgrown Cave Mouth");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(-inward, Vector3.up);  // models face +Z -> face the path
            root.transform.localScale = new Vector3(SizeScale, SizeScale, DepthScale);
            root.isStatic = true;

            var f = (GameObject)PrefabUtility.InstantiatePrefab(frame, root.transform);
            f.transform.localPosition = Vector3.zero; f.transform.localRotation = Quaternion.identity; f.transform.localScale = Vector3.one;
            f.isStatic = true;
            foreach (var mf in f.GetComponentsInChildren<MeshFilter>())
                if (mf.GetComponent<MeshCollider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;

            var c = (GameObject)PrefabUtility.InstantiatePrefab(curtain, root.transform);
            c.transform.localPosition = Vector3.zero; c.transform.localRotation = Quaternion.identity; c.transform.localScale = Vector3.one;
            // no collider on vines: the player walks through them
            foreach (var mf in c.GetComponentsInChildren<MeshFilter>())
            {
                var sway = mf.gameObject.GetComponent<Gamora.Madusha.VineSway>();
                if (sway == null) sway = mf.gameObject.AddComponent<Gamora.Madusha.VineSway>();
                sway.strength = 0.18f;
                sway.speed = 1.0f;
            }

            // hidden rock slab under the mouth: no sky through the terrain holes, solid floor
            var plug = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(plug, "Place Overgrown Cave Mouth");
            plug.name = PlugName;
            plug.transform.position = entrance.transform.position + inward * 3.5f + Vector3.up * (-0.05f - 0.58f);
            plug.transform.rotation = Quaternion.LookRotation(inward, Vector3.up);
            plug.transform.localScale = new Vector3(12f, 1f, 11f);
            var rockMat = AssetDatabase.LoadAssetAtPath<Material>(RockMatPath);
            if (rockMat != null) plug.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
            plug.isStatic = true;

            // backstop: dark rock walls hidden behind the entrance, around (not across) the tunnel,
            // so any small gap around the mouth shows rock instead of sky
            var back = new GameObject("CaveMouth_Backstop");
            Undo.RegisterCreatedObjectUndo(back, "Place Overgrown Cave Mouth");
            back.transform.position = entrance.transform.position + inward * 6.5f + Vector3.up * -0.05f;
            back.transform.rotation = Quaternion.LookRotation(inward, Vector3.up);
            back.isStatic = true;
            // (local x = sideways, y = up, z = along tunnel). Tunnel is 6 m wide x 4.5 m tall.
            AddBackBox(back.transform, rockMat, new Vector3(-7.05f, 6f, 0f), new Vector3(8f, 13f, 1.5f));  // left
            AddBackBox(back.transform, rockMat, new Vector3( 7.05f, 6f, 0f), new Vector3(8f, 13f, 1.5f));  // right
            AddBackBox(back.transform, rockMat, new Vector3(0f, 8.8f, 0f), new Vector3(6.2f, 8.4f, 1.5f));  // top (starts 4.6 m up)

            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("Overgrown cave mouth placed. Press Play to see the vines sway.");
        }

        static void AddBackBox(Transform parent, Material mat, Vector3 localPos, Vector3 size)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Backstop";
            b.transform.SetParent(parent, false);
            b.transform.localPosition = localPos;
            b.transform.localRotation = Quaternion.identity;
            b.transform.localScale = size;
            if (mat != null) b.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(b.GetComponent<BoxCollider>());   // hidden scenery, no collision needed
            b.isStatic = true;
        }
    }
}
