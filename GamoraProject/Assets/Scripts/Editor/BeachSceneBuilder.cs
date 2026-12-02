using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;
using Gamora.Core;
using Gamora.Cutscenes;
using Gamora.Inventory;
using Gamora.Player;
using Gamora.UI;
using Gamora.World;

namespace Gamora.Editor
{
    public static class BeachSceneBuilder
    {
        [MenuItem("Gamora/Build Complete Beach Scene")]
        public static void BuildCompleteBeach()
        {
            EnsureFolder("Assets/Materials");
            EnsureFolder("Assets/Settings");
            EnsureFolder("Assets/Resources/Items");
            EnsureFolder("Assets/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // 1. Art Bible Skybox, Golden-Hour Key Light, Trilight Ambient, Tropical Fog
            SetupLightingAndAtmosphere();

            // 2. URP Global Post-Processing Volume (ACES, Bloom, Vignette, ColorAdjustments)
            SetupGlobalVolume();

            // 3. Import & Auto-Orient Blender Beach_Environment.fbx (+Z = inland/mountain, -Z = ocean)
            var beachFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Beach/Beach_Environment.fbx");
            if (beachFbx == null)
            {
                Debug.LogError("[Gamora] Missing Assets/Models/Beach/Beach_Environment.fbx");
                return;
            }
            var env = (GameObject)PrefabUtility.InstantiatePrefab(beachFbx);
            env.name = "Beach_Environment";

            var distant = env.transform.Find("DistantIsland_Root");
            if (distant != null && distant.position.z < 0f)
                env.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // Add MeshColliders ONLY to walkable/solid terrain, shipwreck, boulders (not sky clouds or distant mountain)
            // NOTE: Never use C# '??' on UnityEngine.Object (fake-null bypasses AddComponent!)
            MeshCollider terrainCollider = null;
            foreach (var mf in env.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.gameObject.name;
                if (n.StartsWith("LowPolyCloud") || n.Contains("Distant") || n.Contains("Tower_") || n.Contains("Volcanic") || n.Contains("Frond") || n.Contains("Fern"))
                    continue;
                var mc = mf.gameObject.GetComponent<MeshCollider>();
                if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                if (n == "BeachTerrain") terrainCollider = mc;
            }

            // Position Shipwreck heroically on the left shoreline of the expanded beach
            var ship = env.transform.Find("Shipwreck_Root");
            if (ship != null)
            {
                ship.position = new Vector3(-16.5f, -0.35f, 3.5f);
                ship.rotation = Quaternion.Euler(-7f, 152f, 20f);
            }

            // Give the distant Radio Tower Beacon a true HDR emissive amber material for Bloom
            var beacon = GameObject.Find("Tower_Beacon");
            if (beacon != null)
            {
                var beaconMat = CreateUrpLit("Assets/Materials/Mat_TowerBeaconHDR.mat", GamoraPalette.AccentAmber, 0.2f, false);
                beaconMat.EnableKeyword("_EMISSION");
                beaconMat.SetColor("_EmissionColor", GamoraPalette.AccentAmber * 6.0f);
                EditorUtility.SetDirty(beaconMat);
                beacon.GetComponent<Renderer>().sharedMaterial = beaconMat;
            }

            Physics.SyncTransforms();

            // 4. Horizon-Spanning Animated Flat-Shaded Low-Poly Ocean (640m x 640m)
            var oceanGo = new GameObject("LowPolyOcean");
            oceanGo.transform.position = new Vector3(0f, 0.05f, 0f);
            oceanGo.AddComponent<MeshFilter>();
            var oceanRen = oceanGo.AddComponent<MeshRenderer>();
            oceanRen.sharedMaterial = CreateUrpLit("Assets/Materials/Mat_OceanWater.mat", GamoraPalette.OceanDeep, smoothness: 0.78f, transparent: false);
            var oceanAnim = oceanGo.AddComponent<OceanWaveAnimator>();
            var oceanSo = new SerializedObject(oceanAnim);
            oceanSo.FindProperty("sizeX").floatValue = 640f;
            oceanSo.FindProperty("sizeZ").floatValue = 640f;
            oceanSo.ApplyModifiedPropertiesWithoutUndo();
            oceanAnim.BuildMeshIfNeeded();

            // 5. Invisible Map Boundaries (sized for expanded 164m beach cove)
            CreateBoundary("Bound_Ocean", new Vector3(0f, 6f, -15f), new Vector3(130f, 16f, 2f));
            CreateBoundary("Bound_Left",  new Vector3(-45f, 6f, 22f), new Vector3(2f, 16f, 110f));
            CreateBoundary("Bound_Right", new Vector3(45f, 6f, 22f),  new Vector3(2f, 16f, 110f));
            CreateBoundary("Bound_Back",  new Vector3(0f, 6f, 54f),   new Vector3(130f, 16f, 2f));

            // 6. Synthesized Audio Manager + Drifting Tropical Sun Motes VFX
            var audioGo = new GameObject("BeachAudioManager");
            audioGo.AddComponent<BeachAudioSynth>();
            CreateAmbientMotes(new Vector3(0f, 4.0f, 18f));

            // 7. EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 8. ItemData ScriptableObjects
            var allItems = CreateDefaultItems();

            // 9. First-Person Player (positioned on golden beach framing Shipwreck + Main Crate + Palms + Mountain Tower)
            if (Camera.main != null) Object.DestroyImmediate(Camera.main.gameObject);
            var player = new GameObject("Player");
            Vector3 spawnGround = SampleTerrain(terrainCollider, 5.2f, -5.5f);
            player.transform.position = spawnGround + Vector3.up * 1.05f;
            player.transform.rotation = Quaternion.Euler(0f, -24f, 0f);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;

            var stats = player.AddComponent<PlayerStats>();
            var inv = player.AddComponent<Inventory.Inventory>();
            var fpc = player.AddComponent<FirstPersonController>();
            var interactor = player.AddComponent<Interactor>();
            var equip = player.AddComponent<PlayerEquipment>();

            WireItemCatalog(inv, allItems);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.farClipPlane = 650f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();

            // Sculpted Blender Torch ViewModel + SpotLight
            var (torchVm, spotLight) = CreateTorchViewModel(camGo.transform);

            // Official SM_HandRadio ViewModel with PBR textures
            var radioVm = CreateOfficialRadioViewModel(camGo.transform);

            WireField(fpc, "cameraPivot", camGo.transform);
            WireField(interactor, "rayOrigin", camGo.transform);
            WireField(equip, "inventory", inv);
            WireField(equip, "torchLight", spotLight);
            WireField(equip, "torchViewModel", torchVm);
            WireField(equip, "radioViewModel", radioVm);

            // 10. Official Wooden Crates (flush on sand) + Sculpted Monkey Cutscene on Hero Crate #1
            var cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WoodenCrate.prefab");
            if (cratePrefab != null)
            {
                // Hero Crate #1 directly in starting sightline
                var c1 = SpawnGroundedCrate(cratePrefab, terrainCollider, "WoodenCrate_MonkeyHero", new Vector2(-0.5f, 5.2f), 18f,
                    ("torch", 1), ("military_radio", 1));
                var lidAnim = c1.AddComponent<CrateLidAnimator>();
                var monkeyCutscene = c1.AddComponent<MonkeyCutscene>();

                var monkeyObj = SpawnLowPolyMonkey(c1.transform.position);
                var fleeTarget = new GameObject("MonkeyFleeTarget");
                fleeTarget.transform.position = SampleTerrain(terrainCollider, 14.5f, 32.0f) + Vector3.up * 0.25f;

                WireField(monkeyCutscene, "monkeyObject", monkeyObj);
                WireField(monkeyCutscene, "fleeTarget", fleeTarget.transform);

                var loot1 = c1.GetComponent<LootContainer>();
                var evt1 = GetUnityEvent(loot1);
                if (evt1 != null)
                {
                    UnityEventTools.AddPersistentListener(evt1, lidAnim.PlayOpen);
                    UnityEventTools.AddPersistentListener(evt1, monkeyCutscene.PlayCutscene);
                }

                // Supply Crates spread across the expanded crash site
                var c2 = SpawnGroundedCrate(cratePrefab, terrainCollider, "WoodenCrate_SuppliesA", new Vector2(-8.2f, 8.5f), -24f,
                    ("bandage", 2), ("energy_drink", 1));
                WireCrateLid(c2);

                var c3 = SpawnGroundedCrate(cratePrefab, terrainCollider, "WoodenCrate_MedPack", new Vector2(11.5f, 11.2f), 36f,
                    ("med_pack", 1), ("apple", 2));
                WireCrateLid(c3);

                var c4 = SpawnGroundedCrate(cratePrefab, terrainCollider, "WoodenCrate_SuppliesB", new Vector2(-4.5f, 22.0f), 12f,
                    ("cloth_scrap", 2), ("energy_drink", 1));
                WireCrateLid(c4);

                var c5 = SpawnGroundedCrate(cratePrefab, terrainCollider, "WoodenCrate_EastCove", new Vector2(19.0f, 3.0f), -42f,
                    ("bandage", 1), ("apple", 2));
                WireCrateLid(c5);
            }

            // 11. Jungle Entrance Gate at the back trail
            var gateGo = new GameObject("JungleEntranceGate");
            gateGo.transform.position = SampleTerrain(terrainCollider, 0f, 43f) + Vector3.up * 2f;
            var gateBox = gateGo.AddComponent<BoxCollider>();
            gateBox.isTrigger = true;
            gateBox.size = new Vector3(11f, 5f, 3f);
            var gate = gateGo.AddComponent<JungleEntranceGate>();

            // 12. Styled Survival HUD + BeachGameUI (FadeOverlay OFF in Edit Mode!)
            CreateStyledHUD(stats, interactor, inv, equip, gate);

            // 13. Save Scene & Register in Build Settings
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Beach.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Beach.unity", true) };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Gamora] Overhauled Beach.unity scene built cleanly.");
        }

        static void SetupLightingAndAtmosphere()
        {
            // Custom Palette Procedural Skybox (never default brown-grey ground)
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_TropicalSky.mat");
            if (skyMat == null)
            {
                skyMat = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(skyMat, "Assets/Materials/Mat_TropicalSky.mat");
            }
            skyMat.SetFloat("_SunDisk", 2f); // High quality sun disk
            skyMat.SetFloat("_SunSize", 0.05f);
            skyMat.SetFloat("_SunSizeConvergence", 5f);
            skyMat.SetFloat("_AtmosphereThickness", 1.25f);
            skyMat.SetColor("_SkyTint", new Color(0.45f, 0.72f, 0.85f));
            skyMat.SetColor("_GroundColor", GamoraPalette.OceanDeep);
            skyMat.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;

            // Golden late-afternoon Key Light angled across the beach so facets & shadows pop
            if (RenderSettings.sun != null)
            {
                RenderSettings.sun.color = GamoraPalette.SunWarm;
                RenderSettings.sun.intensity = 1.35f;
                RenderSettings.sun.shadows = LightShadows.Soft;
                RenderSettings.sun.transform.rotation = Quaternion.Euler(28f, -48f, 0f);
            }

            // Gradient Trilight Ambient (alive shadows, never dead grey)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = GamoraPalette.AmbientSky;
            RenderSettings.ambientEquatorColor = GamoraPalette.AmbientEquator;
            RenderSettings.ambientGroundColor = GamoraPalette.AmbientGround;

            // Soft Tropical Mist Fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = GamoraPalette.FogMist;
            RenderSettings.fogDensity = 0.0042f;
        }

        static void SetupGlobalVolume()
        {
            var profilePath = "Assets/Settings/BeachVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.32f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.65f);

            if (!profile.TryGet<Vignette>(out var vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);

            if (!profile.TryGet<ColorAdjustments>(out var col)) col = profile.Add<ColorAdjustments>(true);
            col.saturation.Override(10f);
            col.contrast.Override(8f);

            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("GlobalVolume_Beach");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static (GameObject, Light) CreateTorchViewModel(Transform camParent)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/LowPolyTorch.fbx");
            GameObject go = fbx != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(fbx)
                : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "TorchViewModel";
            go.transform.SetParent(camParent, false);
            go.transform.localPosition = new Vector3(-0.30f, -0.24f, 0.48f);
            go.transform.localRotation = Quaternion.Euler(4f, 8f, 0f);
            go.transform.localScale = Vector3.one * 1.15f;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            var lightGo = new GameObject("TorchSpotLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.16f);
            var spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 28f;
            spot.spotAngle = 58f;
            spot.intensity = 40f;
            spot.color = GamoraPalette.SunWarm;
            spot.enabled = false;

            go.SetActive(false);
            return (go, spot);
        }

        static GameObject CreateOfficialRadioViewModel(Transform camParent)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OfficialAssets/MilitaryRadio/MilitaryRadio/SM_Models/SM_WalkieTalkie_LongAntenna.fbx");
            var holder = new GameObject("MilitaryRadioViewModel");
            holder.transform.SetParent(camParent, false);
            holder.transform.localPosition = new Vector3(0.28f, -0.13f, 0.48f);
            holder.transform.localRotation = Quaternion.Euler(-6f, -150f, 4f);

            if (fbx != null)
            {
                var meshObj = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                meshObj.transform.SetParent(holder.transform, false);
                var radioMat = CreateTexturedUrpLit(
                    "Assets/Materials/Mat_WalkieTalkie.mat",
                    "Assets/OfficialAssets/MilitaryRadio/MilitaryRadio/T_Textures/T_WalkieTalkie/T_WalkieTalkie_BaseColor.png",
                    "Assets/OfficialAssets/MilitaryRadio/MilitaryRadio/T_Textures/T_WalkieTalkie/T_WalkieTalkie_Normal.png");
                var emTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/OfficialAssets/MilitaryRadio/MilitaryRadio/T_Textures/T_WalkieTalkie/T_WalkeTalkie_Emissieve.png");
                if (emTex != null)
                {
                    radioMat.EnableKeyword("_EMISSION");
                    radioMat.SetTexture("_EmissionMap", emTex);
                    radioMat.SetColor("_EmissionColor", GamoraPalette.AccentAmber * 2.0f);
                    EditorUtility.SetDirty(radioMat);
                }
                foreach (var r in meshObj.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < ms.Length; i++) ms[i] = radioMat;
                    r.sharedMaterials = ms;
                }
                foreach (var c in meshObj.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

                // Normalize scale so handheld walkie-talkie is ~0.30m tall and centered on holder pivot
                meshObj.transform.localPosition = Vector3.zero;
                meshObj.transform.localRotation = Quaternion.identity;
                meshObj.transform.localScale = Vector3.one;
                var b = CalculateBounds(meshObj);
                float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxDim > 0.001f)
                {
                    float sc = 0.32f / maxDim;
                    meshObj.transform.localScale = Vector3.one * sc;
                    var b2 = CalculateBounds(meshObj);
                    meshObj.transform.position += holder.transform.position - b2.center;
                }
            }

            holder.SetActive(false);
            return holder;
        }

        static GameObject SpawnLowPolyMonkey(Vector3 nearCratePos)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Characters/LowPolyMonkey.fbx");
            GameObject monkey = fbx != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(fbx)
                : new GameObject("LowPolyMonkey");
            monkey.name = "BeachMonkey_Actor";
            monkey.transform.position = nearCratePos + Vector3.up * 0.4f;
            foreach (var c in monkey.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            monkey.SetActive(false);
            return monkey;
        }

        static GameObject SpawnGroundedCrate(GameObject prefab, MeshCollider terrainCol, string name, Vector2 xz, float yaw, params (string id, int count)[] items)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            // Auto-normalize Crate.fbx to a real waist-high ~0.95m wooden shipping crate
            var rawBounds = CalculateBounds(go);
            float rawHeight = Mathf.Max(rawBounds.size.y, 0.01f);
            float scaleFactor = 0.95f / rawHeight;
            go.transform.localScale = Vector3.one * scaleFactor;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.position = new Vector3(xz.x, 0f, xz.y);

            Vector3 ground = SampleTerrain(terrainCol, xz.x, xz.y);
            var b = CalculateBounds(go);
            float bottomOffset = go.transform.position.y - b.min.y;
            go.transform.position = new Vector3(xz.x, ground.y + bottomOffset - 0.02f, xz.y);

            // Ensure BoxCollider covers the full normalized crate bounds for reliable [E] raycasts
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            var finalBounds = CalculateBounds(go);
            box.center = go.transform.InverseTransformPoint(finalBounds.center);
            box.size = new Vector3(finalBounds.size.x / scaleFactor, finalBounds.size.y / scaleFactor, finalBounds.size.z / scaleFactor);

            // Pooled loot-burst VFX (palette amber + sand sparks)
            var ps = CreateLootBurstParticles(go.transform, scaleFactor);

            var loot = go.GetComponent<LootContainer>();
            if (loot != null)
            {
                var so = new SerializedObject(loot);
                so.FindProperty("lootBurstParticles").objectReferenceValue = ps;
                var prop = so.FindProperty("loot");
                prop.arraySize = items.Length;
                for (int i = 0; i < items.Length; i++)
                {
                    var el = prop.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("itemId").stringValue = items[i].id;
                    el.FindPropertyRelative("minCount").intValue = items[i].count;
                    el.FindPropertyRelative("maxCount").intValue = items[i].count;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return go;
        }

        static void WireCrateLid(GameObject crate)
        {
            var lid = crate.AddComponent<CrateLidAnimator>();
            var lc = crate.GetComponent<LootContainer>();
            var evt = GetUnityEvent(lc);
            if (evt != null) UnityEventTools.AddPersistentListener(evt, lid.PlayOpen);
        }

        static ParticleSystem CreateLootBurstParticles(Transform parent, float parentScale)
        {
            var go = new GameObject("LootBurstVFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * (0.75f / parentScale);
            go.transform.localScale = Vector3.one / parentScale;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = GamoraPalette.AccentAmber;
            main.gravityModifier = 0.6f;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat")
                ?? new Material(Shader.Find("Sprites/Default"));
            return ps;
        }

        static void CreateAmbientMotes(Vector3 center)
        {
            var go = new GameObject("BeachSunMotesVFX");
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 6f;
            main.startSpeed = 0.25f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new Color(GamoraPalette.SunWarm.r, GamoraPalette.SunWarm.g, GamoraPalette.SunWarm.b, 0.45f);
            main.maxParticles = 35;

            var em = ps.emission;
            em.rateOverTime = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(52f, 6f, 46f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat")
                ?? new Material(Shader.Find("Sprites/Default"));
        }

        static Vector3 SampleTerrain(MeshCollider terrainCol, float x, float z)
        {
            var ray = new Ray(new Vector3(x, 60f, z), Vector3.down);
            if (terrainCol != null && terrainCol.Raycast(ray, out var hit, 120f))
                return hit.point;
            if (Physics.Raycast(ray, out var hitAny, 120f))
                return hitAny.point;
            return new Vector3(x, 0.5f, z);
        }

        static Bounds CalculateBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static List<ItemData> CreateDefaultItems()
        {
            var specs = new (string id, string name, ItemCategory cat, float hp, float stm, float hng)[]
            {
                ("torch",          "Torch",             ItemCategory.Tool,       0,  0,  0),
                ("military_radio", "Military Radio",    ItemCategory.Tool,       0,  0,  0),
                ("bandage",        "Bandage",           ItemCategory.Consumable, 25, 0,  0),
                ("med_pack",       "Military Med Pack", ItemCategory.Consumable, 65, 0,  0),
                ("energy_drink",   "Energy Drink",      ItemCategory.Consumable, 0,  80, 0),
                ("apple",          "Apple",             ItemCategory.Consumable, 0,  0, 22),
                ("cloth_scrap",    "Cloth Scrap",       ItemCategory.Material,   0,  0,  0),
            };
            var list = new List<ItemData>();
            foreach (var s in specs)
            {
                string path = $"Assets/Resources/Items/Item_{s.id}.asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemData>();
                    AssetDatabase.CreateAsset(item, path);
                }
                item.id = s.id;
                item.displayName = s.name;
                item.category = s.cat;
                item.healthRestore = s.hp;
                item.staminaRestore = s.stm;
                item.hungerRestore = s.hng;
                EditorUtility.SetDirty(item);
                list.Add(item);
            }
            return list;
        }

        static void WireItemCatalog(Inventory.Inventory inv, List<ItemData> items)
        {
            var so = new SerializedObject(inv);
            var prop = so.FindProperty("knownItems");
            prop.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateStyledHUD(PlayerStats stats, Interactor interactor, Inventory.Inventory inv, PlayerEquipment equip, JungleEntranceGate gate)
        {
            var canvasGo = new GameObject("SurvivalHUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            var hud = canvasGo.AddComponent<SurvivalHUD>();
            var gameUI = canvasGo.AddComponent<BeachGameUI>();

            // Bottom-left Survival Stats Card (matching reference videos)
            var statsPanel = CreatePanel(canvasGo.transform, "StatsPanel", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 28f), new Vector2(290f, 118f), GamoraPalette.HudPanel);
            var healthBar  = CreateLabeledBar(statsPanel.transform, "HealthBar",  "HP",  new Vector2(16f, -16f), GamoraPalette.HealthRed);
            var staminaBar = CreateLabeledBar(statsPanel.transform, "StaminaBar", "STM", new Vector2(16f, -50f), GamoraPalette.StaminaGold);
            var hungerBar  = CreateLabeledBar(statsPanel.transform, "HungerBar",  "HNG", new Vector2(16f, -84f), GamoraPalette.HungerGreen);

            // Top-left Objective Card with Amber Accent Strip
            var objPanel = CreatePanel(canvasGo.transform, "ObjectivePanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(430f, 92f), GamoraPalette.HudPanel);
            var accent = CreatePanel(objPanel.transform, "AccentStrip", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 0f), GamoraPalette.AccentAmber);
            accent.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
            var objText = CreateTMP(objPanel.transform, "ObjectiveText", Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-24f, -16f), TextAlignmentOptions.MidlineLeft, 20, GamoraPalette.HudText);
            objText.text = "OBJECTIVE\nSearch the crash site crates";

            // Subtle Center Crosshair Dot
            var cross = CreatePanel(canvasGo.transform, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), GamoraPalette.HudText);
            cross.GetComponent<Image>().raycastTarget = false;

            // Bottom-center Interaction Prompt Pill
            var promptPanel = CreatePanel(canvasGo.transform, "PromptPill", new Vector2(0.5f, 0.22f), new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(360f, 52f), GamoraPalette.HudPanel);
            var promptText = CreateTMP(promptPanel.transform, "PromptText", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, 22, GamoraPalette.AccentAmber);
            promptPanel.SetActive(false);

            // Top-center Radio / Gate Subtitle Banner
            var msgPanel = CreatePanel(canvasGo.transform, "MessageBanner", new Vector2(0.5f, 0.88f), new Vector2(0.5f, 0.88f), Vector2.zero, new Vector2(780f, 58f), GamoraPalette.HudPanel);
            var msgText = CreateTMP(msgPanel.transform, "MessageText", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-24f, 0f), TextAlignmentOptions.Center, 20, GamoraPalette.HudText);
            msgPanel.SetActive(false);

            // Right-side Pickup Toast Card
            var toastPanel = CreatePanel(canvasGo.transform, "PickupToastPanel", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(280f, 130f), GamoraPalette.HudPanel);
            var toastText = CreateTMP(toastPanel.transform, "ToastText", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-24f, -16f), TextAlignmentOptions.MidlineRight, 20, GamoraPalette.AccentAmber);
            toastPanel.SetActive(false);

            // Fade overlay — INACTIVE in Edit Mode (activated in BeachGameUI.Start() in Play Mode!)
            var fadeGo = new GameObject("FadeOverlay");
            fadeGo.transform.SetParent(canvasGo.transform, false);
            var fRt = fadeGo.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.sizeDelta = Vector2.zero;
            var fadeImg = fadeGo.AddComponent<Image>();
            fadeImg.color = GamoraPalette.FadeBlack;
            fadeImg.raycastTarget = false;
            fadeGo.SetActive(false);

            WireField(hud, "stats", stats);
            WireField(hud, "interactor", interactor);
            WireField(hud, "inventory", inv);
            WireField(hud, "healthBar", healthBar);
            WireField(hud, "staminaBar", staminaBar);
            WireField(hud, "hungerBar", hungerBar);
            WireField(hud, "promptContainer", promptPanel);
            WireField(hud, "promptText", promptText);

            WireField(gameUI, "inventory", inv);
            WireField(gameUI, "equipment", equip);
            WireField(gameUI, "jungleGate", gate);
            WireField(gameUI, "fadeOverlay", fadeImg);
            WireField(gameUI, "objectiveText", objText);
            WireField(gameUI, "messageText", msgText);
            WireField(gameUI, "messagePanel", msgPanel);
            WireField(gameUI, "toastText", toastText);
            WireField(gameUI, "toastPanel", toastPanel);
        }

        static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bg;
            img.raycastTarget = false;
            return go;
        }

        static Slider CreateLabeledBar(Transform parent, string name, string label, Vector2 pos, Color fillColor)
        {
            var lbl = CreateTMP(parent, name + "_Label", new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(46f, 22f), TextAlignmentOptions.MidlineLeft, 15, GamoraPalette.HudMuted);
            lbl.text = label;
            lbl.fontStyle = FontStyles.Bold;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos + new Vector2(52f, -2f);
            rt.sizeDelta = new Vector2(204f, 18f);
            go.AddComponent<Image>().color = GamoraPalette.HudBarBg;

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one; faRt.sizeDelta = new Vector2(-4f, -4f);

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = fill.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one; fRt.sizeDelta = Vector2.zero;
            fill.AddComponent<Image>().color = fillColor;

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fRt;
            slider.interactable = false;
            slider.value = 1f;
            return slider;
        }

        static TMP_Text CreateTMP(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, TextAlignmentOptions align, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.alignment = align;
            tmp.fontSize = fontSize;
            tmp.color = color;
            return tmp;
        }

        static Material CreateUrpLit(string path, Color color, float smoothness, bool transparent)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material CreateTexturedUrpLit(string path, string albedoPath, string normalPath)
        {
            var mat = CreateUrpLit(path, Color.white, 0.35f, false);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (!string.IsNullOrEmpty(normalPath))
            {
                var imp = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
                var norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (norm != null) { mat.SetTexture("_BumpMap", norm); mat.EnableKeyword("_NORMALMAP"); }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static UnityEngine.Events.UnityEvent GetUnityEvent(LootContainer lc) =>
            typeof(LootContainer).GetField("onFirstOpened", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(lc) as UnityEngine.Events.UnityEvent;

        static void CreateBoundary(string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void WireField(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop != null) prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
