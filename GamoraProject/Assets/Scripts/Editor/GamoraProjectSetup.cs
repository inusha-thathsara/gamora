using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;
using Gamora.Player;
using Gamora.UI;
using Gamora.World;

namespace Gamora.Editor
{
    public static class GamoraProjectSetup
    {
        [MenuItem("Gamora/Setup Official Prefabs & Beach Scene")]
        public static void RunSetup()
        {
            EnsureFolder("Assets/Materials");
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Scenes");

            var matCrate = CreateUrpMaterial("Assets/Materials/Mat_WoodenCrate.mat",
                "Assets/OfficialAssets/WoodenCrate/textures/Crate_Albedo.png",
                "Assets/OfficialAssets/WoodenCrate/textures/Crate_Normal.png", Color.white);

            var matCable = CreateUrpMaterial("Assets/Materials/Mat_PowerCable.mat",
                "Assets/OfficialAssets/PowerCable/Power_Cable_vgyiea1aw_Mid_2K_BaseColor.jpg",
                "Assets/OfficialAssets/PowerCable/Power_Cable_vgyiea1aw_Mid_2K_Normal.jpg", Color.white);

            var matBridge = CreateUrpMaterial("Assets/Materials/Mat_Bridge.mat",
                "Assets/OfficialAssets/Bridge/Bridge_BaseColor.jpg",
                "Assets/OfficialAssets/Bridge/Bridge_Normal.jpg", Color.white);

            var matRadio = CreateUrpMaterial("Assets/Materials/Mat_MilitaryRadio.mat",
                "Assets/OfficialAssets/MilitaryRadio/MilitaryRadio/T_Textures/T_Radio/T_Radio_BaseColor_1.png",
                "Assets/OfficialAssets/MilitaryRadio/MilitaryRadio/T_Textures/T_Radio/T_Radio_Normal_1.png", Color.white);

            var matSand = CreateUrpMaterial("Assets/Materials/Mat_BeachSand.mat", null, null, new Color(0.85f, 0.76f, 0.58f));

            var cratePrefab = CreateAssetPrefab(
                "Assets/OfficialAssets/WoodenCrate/source/Crate/Crate.fbx",
                "Assets/Prefabs/WoodenCrate.prefab", matCrate, useMeshCollider: false, addLootContainer: true);

            var cablePrefab = CreateAssetPrefab(
                "Assets/OfficialAssets/PowerCable/Power_Cable_vgyiea1aw_Mid.fbx",
                "Assets/Prefabs/PowerCable.prefab", matCable, useMeshCollider: false, addLootContainer: false);

            var bridgePrefab = CreateAssetPrefab(
                "Assets/OfficialAssets/Bridge/bridge.fbx",
                "Assets/Prefabs/Bridge.prefab", matBridge, useMeshCollider: true, addLootContainer: false);

            var radioPrefab = CreateAssetPrefab(
                "Assets/OfficialAssets/MilitaryRadio/MilitaryRadio/SM_Models/SM_Radio.fbx",
                "Assets/Prefabs/MilitaryRadio.prefab", matRadio, useMeshCollider: false, addLootContainer: false);

            BuildBeachScene(matSand, cratePrefab, cablePrefab, bridgePrefab, radioPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Gamora] Official prefabs & Beach.unity setup complete.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static Material CreateUrpMaterial(string matPath, string albedoPath, string normalPath, Color baseColor)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.SetColor("_BaseColor", baseColor);

            if (!string.IsNullOrEmpty(albedoPath))
            {
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            }

            if (!string.IsNullOrEmpty(normalPath))
            {
                var importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                if (importer != null && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject CreateAssetPrefab(string fbxPath, string prefabPath, Material mat, bool useMeshCollider, bool addLootContainer)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null)
            {
                Debug.LogWarning($"[Gamora] Missing FBX at {fbxPath}");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;

                if (useMeshCollider && r.GetComponent<MeshCollider>() == null)
                    r.gameObject.AddComponent<MeshCollider>();
            }

            if (!useMeshCollider && instance.GetComponent<Collider>() == null)
            {
                var box = instance.AddComponent<BoxCollider>();
                var bounds = CalculateBounds(instance);
                box.center = instance.transform.InverseTransformPoint(bounds.center);
                box.size = bounds.size;
            }

            if (addLootContainer && instance.GetComponent<LootContainer>() == null)
                instance.AddComponent<LootContainer>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        static Bounds CalculateBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static void BuildBeachScene(Material matSand, GameObject cratePrefab, GameObject cablePrefab, GameObject bridgePrefab, GameObject radioPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Ground
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "BeachGround";
            ground.transform.localScale = new Vector3(10f, 1f, 10f);
            ground.GetComponent<Renderer>().sharedMaterial = matSand;

            // EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Remove default Main Camera and attach a new one to Player
            if (Camera.main != null) Object.DestroyImmediate(Camera.main.gameObject);

            var player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 1.1f, 0f);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;

            var stats = player.AddComponent<PlayerStats>();
            var inv = player.AddComponent<Inventory.Inventory>();
            var fpc = player.AddComponent<FirstPersonController>();
            var interactor = player.AddComponent<Interactor>();

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();

            WireField(fpc, "cameraPivot", camGo.transform);
            WireField(interactor, "rayOrigin", camGo.transform);

            // HUD
            CreateHUD(stats, interactor, inv);

            // Place Official Assets
            if (cratePrefab != null)
            {
                var crate = (GameObject)PrefabUtility.InstantiatePrefab(cratePrefab);
                crate.transform.position = new Vector3(0f, 0.5f, 4f);
                var loot = crate.GetComponent<LootContainer>();
                if (loot != null)
                {
                    var so = new SerializedObject(loot);
                    var prop = so.FindProperty("loot");
                    prop.arraySize = 4;
                    SetLoot(prop.GetArrayElementAtIndex(0), "torch", 1, 1);
                    SetLoot(prop.GetArrayElementAtIndex(1), "military_radio", 1, 1);
                    SetLoot(prop.GetArrayElementAtIndex(2), "bandage", 2, 2);
                    SetLoot(prop.GetArrayElementAtIndex(3), "energy_drink", 1, 1);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            if (radioPrefab != null)
            {
                var radio = (GameObject)PrefabUtility.InstantiatePrefab(radioPrefab);
                radio.transform.position = new Vector3(3f, 0.2f, 5f);
            }

            if (cablePrefab != null)
            {
                var cable = (GameObject)PrefabUtility.InstantiatePrefab(cablePrefab);
                cable.transform.position = new Vector3(-3f, 0.1f, 5f);
            }

            if (bridgePrefab != null)
            {
                var bridge = (GameObject)PrefabUtility.InstantiatePrefab(bridgePrefab);
                bridge.transform.position = new Vector3(0f, 0.2f, 15f);
            }

            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Beach.unity");
        }

        static void SetLoot(SerializedProperty el, string id, int min, int max)
        {
            el.FindPropertyRelative("itemId").stringValue = id;
            el.FindPropertyRelative("minCount").intValue = min;
            el.FindPropertyRelative("maxCount").intValue = max;
        }

        static void WireField(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(fieldName).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateHUD(PlayerStats stats, Interactor interactor, Inventory.Inventory inv)
        {
            var canvasGo = new GameObject("SurvivalHUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            var hud = canvasGo.AddComponent<SurvivalHUD>();

            var healthBar = CreateSlider(canvasGo.transform, "HealthBar", new Vector2(120, -30), new Color(0.85f, 0.2f, 0.2f));
            var staminaBar = CreateSlider(canvasGo.transform, "StaminaBar", new Vector2(120, -60), new Color(0.2f, 0.75f, 0.9f));
            var hungerBar = CreateSlider(canvasGo.transform, "HungerBar", new Vector2(120, -90), new Color(0.95f, 0.55f, 0.15f));

            var promptGo = new GameObject("PromptText");
            promptGo.transform.SetParent(canvasGo.transform, false);
            var rt = promptGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.2f);
            rt.anchorMax = new Vector2(0.5f, 0.2f);
            rt.sizeDelta = new Vector2(400f, 50f);
            var tmp = promptGo.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 24;
            tmp.color = Color.white;

            WireField(hud, "stats", stats);
            WireField(hud, "interactor", interactor);
            WireField(hud, "inventory", inv);
            WireField(hud, "healthBar", healthBar);
            WireField(hud, "staminaBar", staminaBar);
            WireField(hud, "hungerBar", hungerBar);
            WireField(hud, "promptText", tmp);
        }

        static Slider CreateSlider(Transform parent, string name, Vector2 anchoredPos, Color fillColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(200f, 20f);

            var bg = go.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.55f);

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = Vector2.zero;
            faRt.anchorMax = Vector2.one;
            faRt.sizeDelta = Vector2.zero;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = fill.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.sizeDelta = Vector2.zero;
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = fillColor;

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fRt;
            slider.interactable = false;
            slider.value = 1f;
            return slider;
        }
    }
}
