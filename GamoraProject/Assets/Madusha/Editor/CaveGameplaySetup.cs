using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Gamora.Madusha;

namespace Gamora.Editor
{
    /// <summary>
    /// Menu: Gamora > Madusha > Set Up Cave Gameplay
    /// Follows the real tunnel path and places: wall torches, the rest camp (campfire, cooking pot,
    /// bedroll, lantern, crystals, mushrooms) in the big chamber, then the traps (spike plate,
    /// falling rock, gas vent) and the fuse on its pedestal at the end. Everything goes under one
    /// "CaveGameplay" object. Safe to run again: it rebuilds everything.
    /// </summary>
    public static class CaveGameplaySetup
    {
        const string Root = "CaveGameplay";
        const string M = "Assets/Madusha/Models/Cave/";
        // same path as JungleCaveBuilder (offsets from the mountain mouth, x = sideways, y = forward)
        static readonly Vector2[] ControlOffsets =
        { new Vector2(0,-3), new Vector2(0,4), new Vector2(5,10), new Vector2(14,14), new Vector2(24,15), new Vector2(32,18), new Vector2(38,21),
          new Vector2(45,19), new Vector2(49,12), new Vector2(50,4), new Vector2(48,-3) };

        static List<Vector3> _path; static List<float> _len;

        [MenuItem("Gamora/Madusha/Set Up Cave Gameplay")]
        public static void Build()
        {
            var entrance = GameObject.Find("CaveEntrance");
            var chamber = GameObject.Find("CraftingSpot");
            if (entrance == null)
            { EditorUtility.DisplayDialog("Cave Gameplay", "Open the Jungle scene first.", "OK"); return; }
            var old = GameObject.Find(Root); if (old != null) Undo.DestroyObjectImmediate(old);
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;      // the tunnel mesh may face outward
            Physics.SyncTransforms();
            try { BuildInner(entrance, chamber); }
            finally { Physics.queriesHitBackfaces = backfaces; }
        }

        static void BuildInner(GameObject entrance, GameObject chamber)
        {
            var root = new GameObject(Root); Undo.RegisterCreatedObjectUndo(root, "Cave Gameplay");

            BuildPath(entrance.transform.position + new Vector3(0, -0.05f, 3f));
            float total = _len[_len.Count - 1];
            float sChamber = chamber != null ? ClosestS(chamber.transform.position) : total * 0.55f;

            // ---------- wall torches ----------
            var torches = new GameObject("WallTorches"); torches.transform.SetParent(root.transform);
            int side = 1;
            for (float s = 7f; s < total - 3f; s += 8.5f, side = -side)
            {
                if (Mathf.Abs(s - sChamber) < 4f) continue;   // the campfire lights the chamber
                PathAt(s, out var c, out var fwd); var right = Vector3.Cross(Vector3.up, fwd).normalized;
                var o = Floor(c) + Vector3.up * 2.1f;
                if (!Physics.Raycast(o, right * side, out var hit, 10f)) continue;
                var t = Spawn(M + "WallTorch.fbx", hit.point + hit.normal * 0.02f, Quaternion.LookRotation(hit.normal, Vector3.up), torches.transform);
                var flame = Spawn(M + "WallTorch_Flame.fbx", t.transform.position, t.transform.rotation, t.transform);
                var l = AddLight(flame.transform, t.transform.position + hit.normal * 0.35f + Vector3.up * 0.25f, new Color(1f, 0.55f, 0.2f), 7f, 2.5f);
                var ff = flame.AddComponent<FlameFlicker>(); ff.flameLight = l; ff.baseIntensity = 2.5f; ff.spinSpeed = 0f;
            }

            // ---------- rest camp in the chamber ----------
            var camp = new GameObject("RestCamp"); camp.transform.SetParent(root.transform);
            PathAt(sChamber, out var cc, out var cf); var cr = Vector3.Cross(Vector3.up, cf).normalized;
            var fireP = Floor(cc);
            Spawn(M + "Campfire.fbx", fireP, Quaternion.identity, camp.transform);
            var fl = Spawn(M + "Campfire_Flame.fbx", fireP, Quaternion.identity, camp.transform);
            var fireLight = AddLight(fl.transform, fireP + Vector3.up * 0.8f, new Color(1f, 0.5f, 0.15f), 11f, 3f);
            var ff2 = fl.AddComponent<FlameFlicker>(); ff2.flameLight = fireLight; ff2.baseIntensity = 3f;
            var pot = Spawn(M + "CookingPotTripod.fbx", fireP, Quaternion.Euler(0, 20, 0), camp.transform);
            AddBox(pot, new Vector3(0, 0.9f, 0), new Vector3(1.2f, 1.8f, 1.2f), false);
            pot.AddComponent<CookingStation>();
            var bed = Spawn(M + "RestBedroll.fbx", Floor(cc + cr * 2.2f), Quaternion.LookRotation(cr, Vector3.up), camp.transform);
            AddBox(bed, new Vector3(0, 0.15f, 0), new Vector3(1f, 0.3f, 2.1f), false);
            bed.AddComponent<RestSpot>();
            var lan = Spawn(M + "OldLantern.fbx", Floor(cc + cr * 2.4f + cf * 1.4f), Quaternion.identity, camp.transform);
            AddLight(lan.transform, lan.transform.position + Vector3.up * 0.2f, new Color(1f, 0.7f, 0.35f), 4f, 1.2f);
            Spawn(M + "BonesPile.fbx", Floor(cc - cr * 2.6f - cf * 1.5f), Quaternion.Euler(0, 140, 0), camp.transform);
            // crystals + mushrooms against the chamber walls
            int k = 0;
            foreach (var dir in new[] { cr, -cr, (cr + cf).normalized, (-cr - cf).normalized })
            {
                var o = Floor(cc) + Vector3.up * 0.6f;
                if (!Physics.Raycast(o, dir, out var h, 14f)) continue;
                var p = Floor(h.point - dir * 0.8f);
                var isCrystal = (k++ % 2) == 0;
                var g = Spawn(M + (isCrystal ? "CrystalCluster_A.fbx" : "GlowMushrooms.fbx"), p, Quaternion.Euler(0, Random.Range(0, 360), 0), camp.transform);
                AddLight(g.transform, p + Vector3.up * 0.8f, isCrystal ? new Color(0.2f, 1f, 0.9f) : new Color(0.5f, 1f, 0.2f), 4.5f, 1.2f);
            }

            // ---------- traps between the rest chamber and the fuse chamber ----------
            var traps = new GameObject("Traps"); traps.transform.SetParent(root.transform);
            float left = total - sChamber;
            // order of traps after the camp (fractions of the remaining tunnel)
            Spike(traps.transform, sChamber + left * 0.16f);
            Rock(traps.transform, sChamber + left * 0.27f);
            Gas(traps.transform, sChamber + left * 0.38f);
            Spike(traps.transform, sChamber + left * 0.50f);
            Gas(traps.transform, sChamber + left * 0.60f);
            Rock(traps.transform, sChamber + left * 0.70f);
            Spike(traps.transform, sChamber + left * 0.78f);
            float sFuse = total - 4.5f;
            // glowing crystals around the fuse chamber
            PathAt(sFuse, out var xc, out var xf);
            foreach (var dir in new[] { Vector3.Cross(Vector3.up, xf), -Vector3.Cross(Vector3.up, xf), xf })
            {
                var o = Floor(xc) + Vector3.up * 0.6f;
                if (!Physics.Raycast(o, dir, out var h, 14f)) continue;
                var p2 = Floor(h.point - dir * 0.9f);
                var cg = Spawn(M + "CrystalCluster_B.fbx", p2, Quaternion.Euler(0, Random.Range(0, 360), 0), traps.transform);
                AddLight(cg.transform, p2 + Vector3.up * 1f, new Color(0.2f, 1f, 0.9f), 6f, 1.6f);
            }

            // fuse on its pedestal at the end
            PathAt(sFuse, out var fc, out var ffw);
            var fp = Floor(fc);
            var ped = Spawn(M + "FusePedestal.fbx", fp, Quaternion.LookRotation(-ffw, Vector3.up), traps.transform);
            AddBox(ped, new Vector3(0, 0.45f, 0), new Vector3(1.1f, 0.9f, 0.9f), false);
            var fuse = Spawn(M + "Fuse.fbx", fp + Vector3.up * 0.9f, ped.transform.rotation, traps.transform);
            AddBox(fuse, new Vector3(0, 0.05f, 0), new Vector3(0.35f, 0.2f, 0.2f), false);
            var pick = fuse.AddComponent<Gamora.World.PickupItem>();
            var so = new SerializedObject(pick);
            so.FindProperty("itemId").stringValue = "fuse";
            so.FindProperty("displayName").stringValue = "Fuse";
            so.FindProperty("questFlag").enumValueIndex = (int)Gamora.World.QuestFlagType.Fuse;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddLight(fuse.transform, fp + Vector3.up * 1.3f, new Color(1f, 0.6f, 0.2f), 3f, 1.5f);

            Selection.activeGameObject = root;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"Cave gameplay placed. Tunnel length {total:F0} m, rest chamber at {sChamber:F0} m, fuse at {sFuse:F0} m.");
        }

        static void Spike(Transform parent, float s)
        {
            PathAt(s, out var sc, out var sf);
            var sp = Floor(sc); var srot = Quaternion.LookRotation(sf, Vector3.up);
            var g = new GameObject("SpikeTrap"); g.transform.SetParent(parent);
            Spawn(M + "SpikeTrap_Frame.fbx", sp, srot, g.transform);
            var spikes = Spawn(M + "SpikeTrap_Spikes.fbx", sp, srot, g.transform);
            var plate = Spawn(M + "PressurePlate.fbx", sp + sf * -0.2f, srot, g.transform);
            AddBox(plate, new Vector3(0, 0.4f, 0), new Vector3(1.6f, 0.8f, 1.6f), true);
            var st = plate.AddComponent<SpikeTrap>(); st.spikes = spikes.transform;
            Spawn(M + "BonesPile.fbx", Floor(sc + Vector3.Cross(Vector3.up, sf) * 1.6f + sf * 1.2f), Quaternion.Euler(0, Random.Range(0, 360), 0), g.transform);
        }
        static void Rock(Transform parent, float s)
        {
            PathAt(s, out var rc, out var rf);
            var rp = Floor(rc);
            var g = new GameObject("FallingRockTrap"); g.transform.SetParent(parent);
            float ceil = Physics.Raycast(rp + Vector3.up * 0.5f, Vector3.up, out var ch, 15f) ? ch.point.y : rp.y + 4.5f;
            Spawn(M + "LooseCeilingRocks.fbx", new Vector3(rp.x, ceil + 0.1f, rp.z), Quaternion.Euler(0, Random.Range(0, 360), 0), g.transform);
            var boulder = Spawn(M + "FallingBoulder.fbx", new Vector3(rp.x, ceil - 1.8f, rp.z), Quaternion.identity, g.transform);
            var trig = new GameObject("Trigger"); trig.transform.SetParent(g.transform);
            trig.transform.position = rp + Vector3.up * 1f - rf * 1.0f; trig.transform.rotation = Quaternion.LookRotation(rf);
            AddBox(trig, Vector3.zero, new Vector3(4f, 2f, 1.5f), true);
            trig.AddComponent<FallingRockTrap>().boulder = boulder.transform;
        }
        static void Gas(Transform parent, float s)
        {
            PathAt(s, out var gc, out var gf);
            var gp = Floor(gc);
            var vent = Spawn(M + "GasVent.fbx", gp, Quaternion.identity, parent);
            var gz = vent.AddComponent<SphereCollider>(); gz.isTrigger = true; gz.radius = 2.2f; gz.center = Vector3.up * 1f;
            var hz = vent.AddComponent<HazardZone>();
            hz.pulseLight = AddLight(vent.transform, gp + Vector3.up * 0.6f, new Color(0.45f, 1f, 0.15f), 6f, 2f);
            AddGas(vent.transform, gp);
        }

        // ---------- helpers ----------
        static void BuildPath(Vector3 mouth)
        {
            var cp = new List<Vector3>();
            foreach (var o in ControlOffsets) cp.Add(new Vector3(mouth.x + o.x, mouth.y, mouth.z + o.y));
            _path = new List<Vector3>(); _len = new List<float>();
            for (int i = 0; i < cp.Count - 1; i++)
            {
                var a = cp[Mathf.Max(0, i - 1)]; var b = cp[i]; var c = cp[i + 1]; var d = cp[Mathf.Min(cp.Count - 1, i + 2)];
                for (int s = 0; s < 20; s++) _path.Add(CR(a, b, c, d, s / 20f));
            }
            _path.Add(cp[cp.Count - 1]);
            float L = 0; _len.Add(0);
            for (int i = 1; i < _path.Count; i++) { L += Vector3.Distance(_path[i - 1], _path[i]); _len.Add(L); }
        }
        static Vector3 CR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        { float t2 = t * t, t3 = t2 * t; return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3); }
        static void PathAt(float s, out Vector3 pos, out Vector3 fwd)
        {
            int i = 1; while (i < _len.Count - 1 && _len[i] < s) i++;
            float t = Mathf.InverseLerp(_len[i - 1], _len[i], s);
            pos = Vector3.Lerp(_path[i - 1], _path[i], t);
            fwd = _path[i] - _path[i - 1]; fwd.y = 0; fwd.Normalize();
        }
        static float ClosestS(Vector3 p)
        {
            float best = 1e9f, bs = 0;
            for (int i = 0; i < _path.Count; i++) { var d = (new Vector3(_path[i].x, 0, _path[i].z) - new Vector3(p.x, 0, p.z)).sqrMagnitude; if (d < best) { best = d; bs = _len[i]; } }
            return bs;
        }
        static Vector3 Floor(Vector3 p)
        {
            var o = new Vector3(p.x, p.y + 2.5f, p.z);
            foreach (var h in Physics.RaycastAll(o, Vector3.down, 8f))
                if (!h.collider.isTrigger && h.point.y < p.y + 1.5f) return h.point;
            return p;
        }
        static GameObject Spawn(string path, Vector3 pos, Quaternion rot, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { Debug.LogWarning("Missing model: " + path); var e = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path) + " (missing)"); e.transform.SetParent(parent); e.transform.SetPositionAndRotation(pos, rot); return e; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.SetPositionAndRotation(pos, rot);
            return go;
        }
        static Light AddLight(Transform parent, Vector3 worldPos, Color c, float range, float intensity)
        {
            var g = new GameObject("Light"); g.transform.SetParent(parent); g.transform.position = worldPos;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }
        static void AddBox(GameObject go, Vector3 center, Vector3 size, bool trigger)
        {
            var b = go.AddComponent<BoxCollider>(); b.center = center; b.size = size; b.isTrigger = trigger;
        }
        static void AddGas(Transform parent, Vector3 pos)
        {
            var g = new GameObject("GasParticles"); g.transform.SetParent(parent); g.transform.position = pos + Vector3.up * 0.1f;
            g.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var ps = g.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 3f; main.startSpeed = 0.6f; main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startColor = new Color(0.45f, 0.85f, 0.2f, 0.25f); main.maxParticles = 120; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 25f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 25f; sh.radius = 0.4f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(0.5f, 0.9f, 0.2f), 0), new GradientColorKey(new Color(0.3f, 0.6f, 0.1f), 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.35f, 0.2f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            if (mat != null) g.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        }
    }
}
