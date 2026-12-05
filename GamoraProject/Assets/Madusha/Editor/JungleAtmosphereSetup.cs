using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Madusha;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Set Up Jungle Atmosphere
    /// - wind sway on Trees, Plants and the creepy trees (turns off Static on them so they can move)
    /// - creepy procedural soundscape (jungle + cave)
    /// - objectives + radio messages, with a trigger at the cave entrance
    /// Safe to run again (and run it again after "Add Jungle Vegetation" so new plants sway too).
    /// </summary>
    public static class JungleAtmosphereSetup
    {
        const string Root = "JungleAtmosphere";

        [MenuItem("Gamora/Madusha/Set Up Jungle Atmosphere")]
        public static void Build()
        {
            MadushaEditorUtil.DeleteRoots(Root);
            int moving = 0;
            moving += Windify(FindRoot("Trees"), 2.2f);
            moving += Windify(FindRoot("Plants"), 6f);
            var jg = FindRoot("JungleGameplay");
            if (jg != null) moving += Windify(jg.transform.Find("CreepyTrees")?.gameObject, 1.2f);

            var root = new GameObject(Root); Undo.RegisterCreatedObjectUndo(root, "Jungle Atmosphere");
            root.AddComponent<JungleAmbience>();
            root.AddComponent<JungleObjectives>();
            root.AddComponent<DeathRespawn>();
            var dusk = root.AddComponent<JungleDusk>();
            var terrain = JungleTerrainGenerator.FindTargetTerrain();
            var ent = GameObject.Find("CaveEntrance");
            if (terrain != null)
            {
                dusk.startZ = terrain.transform.position.z + 0.06f * terrain.terrainData.size.z;
                dusk.caveZ = ent != null ? ent.transform.position.z : terrain.transform.position.z + 0.8f * terrain.terrainData.size.z;
                AddEyes(root.transform, terrain, 12);
                var wm = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Madusha/Models/Horror/Walker.fbx");
                if (wm != null)
                {
                    var walker = new GameObject("TheWalker"); walker.transform.SetParent(root.transform);
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(wm, walker.transform);
                    inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
                    walker.AddComponent<StalkerWalker>().model = inst.transform;
                }
            }

            var entrance = GameObject.Find("CaveEntrance"); var cave = GameObject.Find("Cave");
            if (entrance != null && cave != null)
            {
                var fwd = cave.transform.forward; fwd.y = 0; fwd.Normalize();
                var t = new GameObject("Trigger_CaveEntered"); t.transform.SetParent(root.transform);
                t.transform.position = entrance.transform.position + fwd * 7f + Vector3.up * 2f;
                t.transform.rotation = Quaternion.LookRotation(fwd);
                var b = t.AddComponent<BoxCollider>(); b.isTrigger = true; b.size = new Vector3(8f, 5f, 2f);
                t.AddComponent<ObjectiveTrigger>().id = "cave";
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"Jungle atmosphere set up: {moving} trees/plants now sway in the wind, creepy sounds + objectives added.");
        }

        static void AddEyes(Transform parent, Terrain t, int count)
        {
            var group = new GameObject("WatchingEyes"); group.transform.SetParent(parent);
            var rng = new System.Random(66);
            var size = t.terrainData.size; var o = t.transform.position;
            var spots = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < count * 3; i++)
            {
                float d = 0.25f + (float)rng.NextDouble() * 0.55f;
                int side = rng.Next(2) == 0 ? 1 : -1;
                float across = JungleTerrainGenerator.PathCenter(d) + side * (10f + (float)rng.NextDouble() * 12f) / size.x;
                var p = new Vector3(o.x + across * size.x, 0, o.z + d * size.z);
                p.y = t.SampleHeight(p) + o.y + 0.8f + (float)rng.NextDouble() * 1.0f;
                spots.Add(p);
            }
            var eyeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Madusha/Materials/Mat_GlowEyesUnlit.mat");
            if (eyeMat == null)
            {
                eyeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Mat_GlowEyesUnlit" };
                eyeMat.SetColor("_BaseColor", new Color(4f, 0.35f, 0.08f));   // HDR: glows in the dark + bloom
                AssetDatabase.CreateAsset(eyeMat, "Assets/Madusha/Materials/Mat_GlowEyesUnlit.mat");
            }
            for (int i = 0; i < count; i++)
            {
                var pair = new GameObject("Eyes"); pair.transform.SetParent(group.transform);
                pair.transform.position = spots[i];
                var eyes = new Transform[2];
                for (int k = 0; k < 2; k++)
                {
                    var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(e.GetComponent<SphereCollider>());
                    e.transform.SetParent(pair.transform, false);
                    e.transform.localPosition = new Vector3(k == 0 ? -0.13f : 0.13f, 0, 0);
                    e.transform.localRotation = Quaternion.Euler(0, 0, k == 0 ? -12f : 12f);   // angry slant
                    e.transform.localScale = new Vector3(0.13f, 0.07f, 0.05f);
                    e.GetComponent<MeshRenderer>().sharedMaterial = eyeMat;
                    e.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    eyes[k] = e.transform;
                }
                var lg = new GameObject("Glow"); lg.transform.SetParent(pair.transform, false); lg.transform.localPosition = new Vector3(0, 0, 0.2f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.15f, 0.05f); l.range = 3.5f; l.intensity = 1.5f; l.shadows = LightShadows.None;
                var ge = pair.AddComponent<GlowingEyes>();
                ge.eyes = eyes; ge.glow = l; ge.otherSpots = spots.ToArray();
            }
        }

        static GameObject FindRoot(string name)
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) if (go.name == name) return go;
            return null;
        }

        static int Windify(GameObject group, float degrees)
        {
            if (group == null) return 0;
            foreach (var tr in group.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);   // static objects can't move
            var w = group.GetComponent<JungleWind>();
            if (w == null) w = Undo.AddComponent<JungleWind>(group);
            w.swayDegrees = degrees;
            return group.transform.childCount;
        }
    }
}
