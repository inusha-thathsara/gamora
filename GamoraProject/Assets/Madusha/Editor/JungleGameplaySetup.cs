using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Gamora.Madusha;
using Gamora.World;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Set Up Jungle Gameplay
    /// Fills the jungle along the real path: creepy trees (some sting when you get close),
    /// poison plants, fruit / items to pick up, and 3 side clearings to explore.
    /// Everything goes under "JungleGameplay". Safe to run again: it rebuilds.
    /// </summary>
    public static class JungleGameplaySetup
    {
        const string Root = "JungleGameplay";
        const string J = "Assets/Models/Jungle/";          // friend's food / plant models (read only)
        const string MJ = "Assets/Madusha/Models/Jungle/";  // creepy trees
        const string MC = "Assets/Madusha/Models/Cave/";    // bones, lantern
        const string H = "Assets/Madusha/Models/Horror/";   // skeleton, machete
        const float StartDepth = 0.08f, EndDepth = 0.78f;   // stay away from the beach gate and the cave mouth

        static Terrain _t; static System.Random _r; static Material _glint;
        static float R(float a, float b) => a + (float)_r.NextDouble() * (b - a);

        [MenuItem("Gamora/Madusha/Set Up Jungle Gameplay")]
        public static void Build()
        {
            _t = JungleTerrainGenerator.FindTargetTerrain();
            if (_t == null) { EditorUtility.DisplayDialog("Jungle Gameplay", "Open the Jungle scene first.", "OK"); return; }
            MadushaEditorUtil.DeleteRoots(Root);
            FoodModelBuilder.EnsureBuilt();
            _glint = MadushaEditorUtil.GlintMaterial();
            _r = new System.Random(4242);
            MakeReadable(MJ + "CreepyTree_A_Vines.fbx"); MakeReadable(MJ + "CreepyTree_B_Vines.fbx"); MakeReadable(MJ + "CreepyTree_C_Vines.fbx");

            var root = new GameObject(Root); Undo.RegisterCreatedObjectUndo(root, "Jungle Gameplay");
            var trees = Child(root, "CreepyTrees"); var plants = Child(root, "PoisonPlants");
            var food = Child(root, "Pickups"); var clear = Child(root, "Clearings");

            // 1) creepy trees in the darker second half of the path, both sides; every 3rd one stings
            int n = 0;
            for (float d = 0.30f; d < EndDepth; d += 0.035f)
            {
                int side = (n % 2 == 0) ? 1 : -1;
                var p = PathSide(d, side, R(5f, 9f));
                CreepyTree(trees.transform, p, n % 3 == 0);
                n++;
            }
            // 2) poison plants right at the path edges (glowing, hurt on touch)
            for (float d = StartDepth + 0.06f; d < EndDepth; d += 0.07f)
                PoisonPlant(plants.transform, PathSide(d + R(-0.01f, 0.01f), _r.Next(2) == 0 ? 1 : -1, R(2.6f, 3.6f)));
            // 3) food / items scattered beside the path
            string[] ids = { "apple", "berries", "coconut", "cloth_scrap" };
            for (float d = StartDepth; d < EndDepth; d += 0.045f)
            {
                var id = ids[_r.Next(ids.Length)];
                Pickup(food.transform, id, PathSide(d, _r.Next(2) == 0 ? 1 : -1, R(1.8f, 3.2f)));
            }
            // 4) side clearings: small detours worth exploring
            Clearing(clear.transform, "FruitGrove", 0.22f, 1, g =>
            {
                for (int i = 0; i < 3; i++) Pickup(g, "apple", Around(g.position, 1.5f, 3f));
                for (int i = 0; i < 3; i++) Pickup(g, "berries", Around(g.position, 1.5f, 3.5f));
                for (int i = 0; i < 2; i++) Pickup(g, "coconut", Around(g.position, 1f, 2.5f));
            });
            Clearing(clear.transform, "DeadCamp", 0.45f, -1, g =>
            {
                Spawn(MC + "BonesPile.fbx", Around(g.position, 0.5f, 1f), g);
                var lan = Spawn(MC + "OldLantern.fbx", Around(g.position, 1f, 1.5f), g);
                AddLight(lan.transform, lan.transform.position + Vector3.up * 0.2f, new Color(1f, 0.65f, 0.3f), 5f, 1.2f);
                for (int i = 0; i < 3; i++) Pickup(g, "cloth_scrap", Around(g.position, 1f, 3f));
                Pickup(g, "coconut", Around(g.position, 1.5f, 3f));
                for (int i = 0; i < 3; i++) CreepyTree(g, Around(g.position, 5f, 7f), true);
            });
            Clearing(clear.transform, "PoisonGarden", 0.65f, 1, g =>
            {
                for (int i = 0; i < 6; i++) PoisonPlant(g, Around(g.position, 1.5f, 4f));
                for (int i = 0; i < 2; i++) Pickup(g, "berries", Around(g.position, 0.5f, 1.2f));   // reward in the middle
                Pickup(g, "apple", g.position);
            });

            // 5) lots more food / items all over the walkable jungle (not just the path)
            var wild = Child(root, "WildPickups"); int placed = 0;
            for (int tries = 0; tries < 600 && placed < 30; tries++)
            {
                float d = R(StartDepth, EndDepth);
                var p = PathSide(d, _r.Next(2) == 0 ? 1 : -1, R(5f, 38f));
                var onPath = PathSide(d, 0, 0);
                if (Mathf.Abs(p.y - onPath.y) > 2.5f) continue;            // too high: that's the mountains
                Pickup(wild.transform, ids[_r.Next(ids.Length)], p); placed++;
            }

            // 5b) torch batteries: a few, so the player has to look for them
            var bats = Child(root, "Batteries");
            foreach (var d in new[] { 0.28f, 0.52f, 0.7f })
                Pickup(bats.transform, "battery", PathSide(d, _r.Next(2) == 0 ? 1 : -1, R(2.5f, 4f)));
            var dc = GameObject.Find("DeadCamp");
            if (dc != null) Pickup(bats.transform, "battery", Around(dc.transform.position, 1f, 2f));

            // 6) horror notes from the lost army crew
            var notes = Child(root, "Notes");
            MadushaEditorUtil.SpawnNote(notes.transform, PathSide(0.15f, 1, 2.2f), "Pvt. Silva - Day 3",
                "The chopper went down in the storm.\n\nSergeant says the radio tower on the mountain can still call for help. We need a fuse, fuel and a power cable.\n\nThe jungle is quiet. Too quiet.");
            MadushaEditorUtil.SpawnNote(notes.transform, PathSide(0.40f, -1, 2.4f), "Pvt. Silva - Day 4",
                "Something follows us after sunset.\n\nRed eyes between the trees. When you look straight at them, they're gone.\n\nPerera says it's monkeys.\nMonkeys don't growl.");
            var camp = GameObject.Find("DeadCamp");
            MadushaEditorUtil.SpawnNote(notes.transform, camp != null ? Around(camp.transform.position, 0.8f, 1.5f) : PathSide(0.45f, -1, 9f), "Cpl. Perera",
                "Don't rest near the dead trees.\n\nThe thorns moved. I swear the thorns MOVED.\n\nSilva is gone. Only his boots are left.");
            MadushaEditorUtil.SpawnNote(notes.transform, PathSide(0.75f, 1, 2.4f), "Sgt. Fernando",
                "We stored the spare fuses in the old supply cave, north past the dead trees.\n\nI rigged it with traps to keep looters out: spike plates, loose rocks, the gas vents.\n\nMind your step.");

            // 7) Kumara's skeleton near the cave entrance, against a creepy tree, machete in the dirt, the lock code note
            var dead = Child(root, "DeadSoldier");
            // right before the cave: the last thing the player sees before going in
            var sp = PathSide(0.77f, -1, 6.5f); var toPath = PathSide(0.77f, 0, 0) - sp; toPath.y = 0;
            var face = Quaternion.LookRotation(toPath.normalized, Vector3.up);      // models face +Z: he sits looking at the path
            CreepyTree(dead.transform, sp - toPath.normalized * 0.9f, false);
            var sk = Spawn(H + "Skeleton_Slumped.fbx", sp, dead.transform, face);
            var mpos = sp + face * new Vector3(0.6f, 0, 0.5f); mpos.y = _t.SampleHeight(mpos) + _t.transform.position.y - 0.12f;
            var mach = Spawn(H + "Machete.fbx", mpos, dead.transform, face * Quaternion.Euler(12, 0, 18));
            AddLight(sk.transform, sp + Vector3.up * 1.2f + face * Vector3.forward * 0.8f, new Color(0.6f, 0.7f, 1f), 4f, 0.9f);   // cold moonlight
            MadushaEditorUtil.SpawnNote(dead.transform, sp + face * new Vector3(-0.5f, 0, 0.7f), "Kumara",
                "If anyone finds this... I couldn't reach the cave.\n\nThe old ones carved a lock on the fuse door. I wrote their rhyme down, left to right, so I won't forget:\n\nFirst, what watches us from the trees.\nThen, what it hides behind at night.\nThen, where the tower stands.\nLast, what we'll never see again.\n\nBeware the walkers in the dark. If you hear footsteps behind you, don't run.\nTurn around and LOOK.");

            Selection.activeGameObject = root;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("Jungle gameplay placed: creepy trees, poison plants, pickups and 3 clearings (FruitGrove, DeadCamp, PoisonGarden).");
        }

        // ---------- builders ----------
        static void CreepyTree(Transform parent, Vector3 pos, bool stings)
        {
            string v = "ABC"[_r.Next(3)].ToString();
            var rot = Quaternion.Euler(0, R(0, 360), 0);
            var t = Spawn(MJ + "CreepyTree_" + v + ".fbx", pos, parent, rot);
            t.transform.localScale = Vector3.one * R(0.9f, 1.25f);
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            var vines = Spawn(MJ + "CreepyTree_" + v + "_Vines.fbx", pos, t.transform, rot);
            vines.transform.localScale = Vector3.one;
            foreach (var mf in vines.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<VineSway>();
            if (stings)
            {
                var z = new GameObject("ThornZone"); z.transform.SetParent(t.transform, false);
                var sc = z.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 2.2f; sc.center = Vector3.up * 1f;
                var hz = z.AddComponent<HazardZone>(); hz.damagePerSecond = 6f; hz.warningMessage = "The tree's thorns sting you!";
                hz.pulseLight = AddLight(z.transform, pos + Vector3.up * 1.5f, new Color(0.8f, 0.1f, 0.05f), 3.5f, 0.6f);
                hz.pulseSpeed = 1.2f;
            }
        }
        static void PoisonPlant(Transform parent, Vector3 pos)
        {
            var p = Spawn(J + "LowPolyHazardPlant.fbx", pos, parent, Quaternion.Euler(0, R(0, 360), 0));
            p.transform.localScale = Vector3.one * R(0.9f, 1.3f);
            var sc = p.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 1.3f; sc.center = Vector3.up * 0.6f;
            var hz = p.AddComponent<HazardZone>(); hz.damagePerSecond = 10f; hz.warningMessage = "Poison plant! Don't touch it.";
            hz.pulseLight = AddLight(p.transform, pos + Vector3.up * 0.7f, new Color(0.7f, 0.2f, 1f), 3f, 1f);
        }
        public static void Pickup(Transform parent, string id, Vector3 pos)
        {
            if (_r == null) _r = new System.Random(4243);
            if (_glint == null) _glint = MadushaEditorUtil.GlintMaterial();
            string label = id == "apple" ? "Apple" : id == "berries" ? "Berries" : id == "coconut" ? "Coconut" : id == "battery" ? "Battery" : "Cloth Scrap";
            string model = ModelFor(id);
            var g = Spawn(model, pos + (model.EndsWith(".prefab") ? Vector3.zero : Vector3.up * 0.05f), parent, Quaternion.Euler(0, R(0, 360), 0));
            g.name = "Pickup_" + label;
            var b = g.AddComponent<BoxCollider>(); b.center = Vector3.up * 0.25f; b.size = new Vector3(0.7f, 0.6f, 0.7f);   // easy to aim at
            foreach (var rr in g.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pick = g.AddComponent<MadushaPickup>();   // our own pickup: respects the bag limit, floating glint instead of a real light (much faster)
            pick.itemId = id; pick.displayName = label; pick.glintMaterial = _glint;
        }
        /// <summary>Model used for a pickup id (berries + coconut = our nicer procedural low-poly models).</summary>
        public static string ModelFor(string id) =>
            id == "apple" ? J + "LowPolyApple.fbx" :
            id == "berries" ? FoodModelBuilder.BerriesPrefab :
            id == "coconut" ? FoodModelBuilder.CoconutPrefab :
            id == "battery" ? FoodModelBuilder.BatteryPrefab : J + "LowPolyClothScrap.fbx";

        static void Clearing(Transform parent, string name, float depth, int side, System.Action<Transform> fill)
        {
            var g = new GameObject(name).transform; g.SetParent(parent);
            // go out from the path up to 14 m, but stop where the ground gets too high (mountain)
            var basePos = PathSide(depth, 0, 0);
            float dist = 14f;
            for (; dist > 6f; dist -= 1f) { var p = PathSide(depth, side, dist); if (Mathf.Abs(p.y - basePos.y) < 2.5f) break; }
            g.position = PathSide(depth, side, dist);
            fill(g);
        }

        // ---------- helpers ----------
        static Vector3 PathSide(float depth, int side, float metres)
        {
            var size = _t.terrainData.size; var o = _t.transform.position;
            float across = JungleTerrainGenerator.PathCenter(depth) + side * metres / size.x;
            var p = new Vector3(o.x + across * size.x, 0, o.z + depth * size.z);
            p.y = _t.SampleHeight(p) + o.y;
            return p;
        }
        static Vector3 Around(Vector3 c, float min, float max)
        {
            float a = R(0, Mathf.PI * 2), d = R(min, max);
            var p = c + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
            p.y = _t.SampleHeight(p) + _t.transform.position.y;
            return p;
        }
        static GameObject Child(GameObject parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent.transform); return g; }
        static GameObject Spawn(string path, Vector3 pos, Transform parent, Quaternion? rot = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { Debug.LogWarning("Missing model: " + path); var e = new GameObject("missing " + path); e.transform.SetParent(parent); e.transform.position = pos; return e; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
            return go;
        }
        static Light AddLight(Transform parent, Vector3 pos, Color c, float range, float intensity)
        {
            var g = new GameObject("Light"); g.transform.SetParent(parent); g.transform.position = pos;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }
        static void MakeReadable(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp != null && !imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); }
        }
    }
}
