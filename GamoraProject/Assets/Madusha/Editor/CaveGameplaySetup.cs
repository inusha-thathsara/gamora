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
        const string H = "Assets/Madusha/Models/Horror/";
        // same path as JungleCaveBuilder (offsets from the mountain mouth, x = sideways, y = forward)
        static readonly Vector2[] ControlOffsets =
        { new Vector2(0,-3), new Vector2(0,4), new Vector2(5,10), new Vector2(14,14), new Vector2(24,15), new Vector2(32,18), new Vector2(38,21),
          new Vector2(45,19), new Vector2(49,12), new Vector2(50,4), new Vector2(48,-3) };

        static List<Vector3> _path; static List<float> _len; static bool _spikeNoteDone;

        [MenuItem("Gamora/Madusha/Set Up Cave Gameplay")]
        public static void Build()
        {
            var entrance = GameObject.Find("CaveEntrance");
            var chamber = GameObject.Find("CraftingSpot");
            if (entrance == null)
            { EditorUtility.DisplayDialog("Cave Gameplay", "Open the Jungle scene first.", "OK"); return; }
            MadushaEditorUtil.DeleteRoots(Root);
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;      // the tunnel mesh may face outward
            Physics.SyncTransforms();
            try { BuildInner(entrance, chamber); }
            finally { Physics.queriesHitBackfaces = backfaces; }
        }

        static void BuildInner(GameObject entrance, GameObject chamber)
        {
            _spikeNoteDone = false;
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

            // ---------- crystal door sealing the fuse chamber ----------
            float sDoor = total - 13f;
            var door = Door(root.transform, sDoor);

            // ---------- notes in the cave ----------
            var caveNotes = new GameObject("Notes"); caveNotes.transform.SetParent(root.transform);
            MadushaEditorUtil.SpawnNote(caveNotes.transform, Floor(cc + cr * 1.2f - cf * 1.6f), "Sgt. Fernando",
                "This fire is the only safe place. Rest here.\n\nThe fuse door has an old stone lock. It only wakes when you set three glowing crystals into it. Small ones grow out of the tunnel walls further in - break them off.\n\nKumara knew the symbol order. He went into the jungle and never came back.");
            {
                PathAt(sDoor - 1.5f, out var nc, out var nf);
                MadushaEditorUtil.SpawnNote(caveNotes.transform, Floor(nc - nf * 2.5f + Vector3.Cross(Vector3.up, nf) * 1.5f), "Sgt. Fernando - last entry",
                    "The fuse is behind this wall.\n\nIf you're reading this, finish what we couldn't. Fix the tower. Send the signal.\n\nDon't let the jungle keep you.");
            }

            // ---------- traps between the rest chamber and the door ----------
            var traps = new GameObject("Traps"); traps.transform.SetParent(root.transform);
            float left = (sDoor - 4f) - sChamber;
            Spike(traps.transform, sChamber + left * 0.14f);
            Rock(traps.transform, sChamber + left * 0.26f);
            Gas(traps.transform, sChamber + left * 0.40f);
            Spike(traps.transform, sChamber + left * 0.55f);
            Gas(traps.transform, sChamber + left * 0.70f);
            Rock(traps.transform, sChamber + left * 0.84f);
            Spike(traps.transform, sChamber + left * 0.97f);

            // 3 puzzle crystals hidden against the walls between the camp and the door
            var puzzle = new GameObject("PuzzleCrystals"); puzzle.transform.SetParent(root.transform);
            int sideSign = -1;
            foreach (var f in new[] { 0.2f, 0.62f, 0.9f })
            {
                PathAt(sChamber + left * f, out var pc, out var pf);
                var dir = Vector3.Cross(Vector3.up, pf).normalized * sideSign; sideSign = -sideSign;
                var o = Floor(pc) + Vector3.up * 0.8f;
                Vector3 p3 = Physics.Raycast(o, dir, out var hh, 12f) ? Floor(hh.point - dir * 0.7f) : Floor(pc + dir * 2.2f);
                var cg = Spawn(M + "CrystalCluster_A.fbx", p3, Quaternion.Euler(0, Random.Range(0, 360), 0), puzzle.transform);
                cg.name = "PuzzleCrystal";
                cg.transform.localScale = Vector3.one * 0.45f;                       // small, easy to miss
                AddBox(cg, new Vector3(0, 0.8f, 0), new Vector3(2.4f, 2.4f, 2.4f), false);   // (x0.45 = ~1 m box to aim at)
                var pzc = cg.AddComponent<PuzzleCrystal>();
                pzc.glow = AddLight(cg.transform, p3 + Vector3.up * 0.5f, new Color(0.2f, 0.4f, 0.6f), 2.5f, 0.35f);
                pzc.door = door; door.crystals.Add(pzc);
            }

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

            // ---------- torch batteries: one at the camp, one between the traps ----------
            var bat = new GameObject("Batteries"); bat.transform.SetParent(root.transform);
            JungleGameplaySetup.Pickup(bat.transform, "battery", Floor(cc + cr * 2.6f - cf * 0.8f));
            { PathAt(sChamber + left * 0.48f, out var bc, out var bf); JungleGameplaySetup.Pickup(bat.transform, "battery", Floor(bc + Vector3.Cross(Vector3.up, bf) * 1.3f)); }

            // ---------- a dark pool with dripping water in the rest chamber ----------
            CavePool(root.transform, cc, cr, cf);
            // ---------- bats burst out of the cave the first time the player comes near ----------
            Bats(root.transform, entrance.transform.position, total);

            Selection.activeGameObject = root;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"Cave gameplay placed. Tunnel length {total:F0} m, rest chamber at {sChamber:F0} m, fuse at {sFuse:F0} m.");
        }

        static CrystalDoor Door(Transform parent, float s)
        {
            PathAt(s, out var dc, out var df);
            var dp = Floor(dc);
            float ceil = Physics.Raycast(dp + Vector3.up * 0.5f, Vector3.up, out var ch, 15f) ? ch.point.y - dp.y : 5f;
            float half = 4f;
            var right = Vector3.Cross(Vector3.up, df).normalized;
            if (Physics.Raycast(dp + Vector3.up * 1f, right, out var hr, 10f) && Physics.Raycast(dp + Vector3.up * 1f, -right, out var hl, 10f))
                half = (hr.distance + hl.distance) * 0.5f;
            var g = new GameObject("CrystalDoor"); g.transform.SetParent(parent);
            g.transform.position = dp; g.transform.rotation = Quaternion.LookRotation(df, Vector3.up);
            // three big rock slabs stacked to fill the tunnel
            for (int i = 0; i < 3; i++)
            {
                var r = Spawn(M + "CaveRock_C.fbx", dp + right * (i - 1) * half * 0.6f + Vector3.up * -0.3f, Quaternion.LookRotation(df, Vector3.up) * Quaternion.Euler(0, Random.Range(-10f, 10f), 0), g.transform);
                r.transform.localScale = new Vector3(1.1f, (ceil + 0.5f) / 2.8f, 1.1f);
            }
            var b = g.AddComponent<BoxCollider>(); b.center = new Vector3(0, ceil * 0.5f, 0); b.size = new Vector3(half * 2f + 0.5f, ceil + 0.5f, 1.6f);
            // glowing rune light so the player notices it
            AddLight(g.transform, dp - df * 1.2f + Vector3.up * 2.5f, new Color(0.3f, 0.8f, 1f), 5f, 1.2f);
            var d = g.AddComponent<CrystalDoor>();
            // stone symbol lock on the front of the door (sinks with it)
            var panel = Spawn(H + "SymbolLock_Panel.fbx", dp - df * 0.95f + Vector3.up * 0.55f, Quaternion.LookRotation(-df, Vector3.up), g.transform);
            var lk = panel.AddComponent<SymbolLock>(); lk.door = d; d.symbolLock = lk;
            var dials = new System.Collections.Generic.List<SymbolDial>();
            for (int i = 0; i < 4; i++)
            {
                var dial = Spawn(H + "SymbolLock_Dial.fbx", Vector3.zero, Quaternion.identity, panel.transform);
                dial.transform.localPosition = new Vector3(0.66f - i * 0.44f, 0.45f, 0.2f);
                dial.transform.localRotation = Quaternion.Euler(0, 60f * Random.Range(1, 6), 0);   // start scrambled
                var bc = dial.AddComponent<BoxCollider>(); bc.size = new Vector3(0.42f, 0.36f, 0.42f);
                dials.Add(dial.AddComponent<SymbolDial>());
            }
            lk.dials = dials.ToArray();
            AddLight(panel.transform, panel.transform.position - df * 0.8f + Vector3.up * 0.6f, new Color(0.3f, 0.85f, 1f), 3f, 0.8f);
            // trigger in front of the door -> "find 3 crystals" objective
            var t = new GameObject("Trigger_Door"); t.transform.SetParent(g.transform);
            t.transform.position = dp - df * 4f + Vector3.up * 1.5f; t.transform.rotation = g.transform.rotation;
            AddBox(t, Vector3.zero, new Vector3(half * 2f, 3f, 2f), true);
            t.AddComponent<ObjectiveTrigger>().id = "door";
            return d;
        }

        static void CavePool(Transform parent, Vector3 cc, Vector3 cr, Vector3 cf)
        {
            // try a few spots around the chamber and keep the flattest, roomiest one (away from fire and bedroll)
            const int seg = 24;
            float[] bestR = null; Vector3 centre = Vector3.zero; float level = 0f, bestArea = -1f;
            foreach (var dir in new[] { (-cr + cf * 0.8f).normalized, -cr, (-cr - cf * 0.8f).normalized, cf, -cf, (cr - cf).normalized })
            {
                var o = Floor(cc) + Vector3.up * 0.6f;
                float d = Physics.Raycast(o, dir, out var hit, 14f) ? hit.distance : 6f;
                foreach (var k in new[] { 0.5f, 0.65f })
                {
                    var c = Floor(cc + dir * d * k);
                    if ((c - cc).magnitude < 2.2f || (c - (cc + cr * 2.2f)).magnitude < 1.8f) continue;
                    float lv = c.y + 0.04f;
                    var radii = new float[seg]; float area = 0f;
                    for (int i = 0; i < seg; i++)
                    {
                        float a = i * Mathf.PI * 2f / seg; var v = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        float r = 0.2f;
                        while (r < 1.6f)
                        {
                            float y = Floor(c + v * (r + 0.1f)).y;
                            if (y > lv + 0.01f) { r += 0.1f; break; }    // floor rises above the water: tuck the edge under it
                            if (y < lv - 0.12f) break;                     // floor drops away: stop before the drop
                            r += 0.1f;
                        }
                        radii[i] = r; area += r * r;
                    }
                    if (area > bestArea) { bestArea = area; bestR = radii; centre = c; level = lv; }
                }
            }
            if (bestR == null) return;

            var verts = new List<Vector3> { Vector3.zero }; var tris = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, r = (bestR[i] + bestR[(i + 1) % seg] + bestR[(i + seg - 1) % seg]) / 3f;   // smooth the outline
                verts.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
            float radius = 0f; foreach (var r in bestR) radius = Mathf.Max(radius, r);
            for (int i = 0; i < seg; i++) { tris.Add(0); tris.Add((i + 1) % seg + 1); tris.Add(i + 1); }
            var mesh = new Mesh { name = "CavePool" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0f) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            mesh = MadushaEditorUtil.SaveMeshAsset(mesh, "Assets/Madusha/Meshes/CavePool.asset");

            var g = new GameObject("CavePool"); g.transform.SetParent(parent);
            g.transform.position = new Vector3(centre.x, level, centre.z);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MadushaEditorUtil.Lit("Mat_CaveWater", new Color(0.03f, 0.08f, 0.09f), 0.95f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lw = g.AddComponent<LiveWater>(); lw.calmStrength = 0.08f; lw.drift = new Vector2(0.003f, 0.002f); lw.deepColor = new Color(0.02f, 0.05f, 0.06f);

            // water dripping from the ceiling into the pool
            float ceil = Physics.Raycast(g.transform.position + Vector3.up * 0.3f, Vector3.up, out var ch, 12f) ? ch.point.y - 0.1f : level + 4f;
            var dg = new GameObject("CeilingDrips"); dg.transform.SetParent(g.transform);
            dg.transform.position = new Vector3(centre.x, ceil, centre.z);
            var ps = dg.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = Mathf.Sqrt(2f * Mathf.Max(0.5f, ceil - level) / 9.81f);
            main.startSpeed = 0f; main.startSize = 0.03f; main.gravityModifier = 1f; main.maxParticles = 40;
            main.startColor = new Color(0.7f, 0.85f, 0.9f, 0.7f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 3f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius * 0.5f;
            var pr = dg.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = MadushaEditorUtil.ParticleMaterial(); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        static void Bats(Transform parent, Vector3 entrancePos, float total)
        {
            var route = new List<Vector3>();
            float sStart = Mathf.Min(total * 0.42f, 34f);
            for (float s = sStart; s > 0.5f; s -= 2f)                      // deep inside -> the mouth, halfway up the tunnel
            {
                PathAt(s, out var c, out _);
                var fl = Floor(c);
                float ceil = Physics.Raycast(fl + Vector3.up * 0.5f, Vector3.up, out var h, 12f) ? h.point.y : fl.y + 4f;
                route.Add(new Vector3(c.x, fl.y + Mathf.Clamp((ceil - fl.y) * 0.55f, 1.5f, 3f), c.z));
            }
            PathAt(0.5f, out var m, out var inward);
            var mouth = Floor(m) + Vector3.up * 2.2f;
            route.Add(mouth);
            float mouthDist = 0f;
            for (int i = 1; i < route.Count; i++) mouthDist += Vector3.Distance(route[i - 1], route[i]);
            var outward = -inward; var side = Vector3.Cross(Vector3.up, outward).normalized;
            route.Add(mouth + outward * 5f + Vector3.up * 2f);              // out over the player and up into the sky
            route.Add(mouth + outward * 13f + Vector3.up * 6f + side * 2f);
            route.Add(mouth + outward * 24f + Vector3.up * 14f + side * 6f);
            route.Add(mouth + outward * 38f + Vector3.up * 28f + side * 12f);

            var g = new GameObject("BatSwarm"); g.transform.SetParent(parent);
            var bs = g.AddComponent<BatSwarm>();
            bs.route = route.ToArray(); bs.mouthDistance = mouthDist;
            bs.triggerPoint = entrancePos; bs.triggerDistance = 18f;
            bs.batMaterial = MadushaEditorUtil.Lit("Mat_Bat", new Color(0.05f, 0.04f, 0.045f), 0.2f);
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
            var bonesPos = Floor(sc + Vector3.Cross(Vector3.up, sf) * 1.6f + sf * 1.2f);
            Spawn(M + "BonesPile.fbx", bonesPos, Quaternion.Euler(0, Random.Range(0, 360), 0), g.transform);
            if (!_spikeNoteDone)
            {
                _spikeNoteDone = true;
                MadushaEditorUtil.SpawnNote(g.transform, bonesPos + sf * 0.6f, "Scribbled in blood", "the plate clicked.\n\ni didn't move fast enough.\n\ntell my mother");
            }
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
