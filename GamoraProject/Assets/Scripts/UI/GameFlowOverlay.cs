using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Inventory;
using Gamora.Player;
using Gamora.World;
using InvComponent = Gamora.Inventory.Inventory;

namespace Gamora.UI
{
    /// <summary>
    /// Automatically attaches Pause ([Esc]), Controls Reference, and Death/Retry overlays
    /// to every gameplay scene so all 5 island scenes share consistent menu controls.
    /// </summary>
    public class GameFlowOverlay : MonoBehaviour
    {
        static bool _sceneHookRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void RegisterSceneHook()
        {
            if (!_sceneHookRegistered)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                _sceneHookRegistered = true;
            }

            // If multiple scenes were left open additively in the Editor when pressing Ctrl+P,
            // reload only the active scene cleanly so Ctrl+P matches Restart Scene.
            if (SceneManager.sceneCount > 1)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
                return;
            }

            TryAttachToScene(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryAttachToScene(scene);

        static void TryAttachToScene(Scene scene)
        {
            if (scene.name == "MainMenu") return;
            if (FindAnyObjectByType<PlayerStats>() == null) return;
            if (FindAnyObjectByType<GameFlowOverlay>() != null) return;

            var go = new GameObject("GameFlowOverlay");
            go.AddComponent<GameFlowOverlay>();
            if (FindAnyObjectByType<IslandMinimap>() == null)
                go.AddComponent<IslandMinimap>();
        }

        PlayerStats _stats;
        FirstPersonController _fpc;
        InvComponent _inventory;
        TowerRepairController _repairController;
        GameObject _pausePanel;
        GameObject _controlsPanel;
        GameObject _backpackPanel;
        TMP_Text _backpackQuestText;
        TMP_Text _backpackItemsText;
        Button _craftBandageButton;
        TMP_Text _craftBandageLabel;
        GameObject _deathPanel;
        bool _isPaused;
        bool _backpackOpen;
        bool _hasCheckpointRespawn;

        static readonly (string Id, string Label)[] QuestGearOrder =
        {
            ("torch", "Torch [F]"),
            ("military_radio", "Military Radio [R]"),
            ("fuse", "Tower Fuse"),
            ("fuel", "Fuel Canister"),
            ("power_cable", "Power Cable")
        };

        void Awake()
        {
            _stats = FindAnyObjectByType<PlayerStats>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _inventory = FindAnyObjectByType<InvComponent>();
            _repairController = FindAnyObjectByType<TowerRepairController>();
            // Skip death overlay if the scene has a custom checkpoint respawn (e.g. Madusha's Jungle DeathRespawn)
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (mb != null && mb.GetType().Name == "DeathRespawn")
                {
                    _hasCheckpointRespawn = true;
                    break;
                }
            }

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            BuildCanvas();
        }

        void OnEnable()
        {
            if (_stats != null && !_hasCheckpointRespawn)
                _stats.OnPlayerDied += HandleDeath;
            if (_inventory != null)
                _inventory.OnInventoryChanged += RefreshBackpack;
        }

        void OnDisable()
        {
            Time.timeScale = 1f;
            if (_stats != null && !_hasCheckpointRespawn)
                _stats.OnPlayerDied -= HandleDeath;
            if (_inventory != null)
                _inventory.OnInventoryChanged -= RefreshBackpack;
        }

        void Update()
        {
            if (_stats != null && _stats.IsDead) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (_repairController != null && _repairController.IsTuningOpen) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_backpackOpen) ToggleBackpack(false);
                else TogglePause(!_isPaused);
            }
            else if (!_isPaused && (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame))
            {
                ToggleBackpack(!_backpackOpen);
            }
        }

        public void TogglePause(bool pause)
        {
            if (pause && _backpackOpen) SetBackpackVisible(false);
            _isPaused = pause;
            Time.timeScale = pause ? 0f : 1f;
            if (_fpc != null) _fpc.enabled = !pause;
            Cursor.lockState = pause ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = pause;
            if (_pausePanel != null) _pausePanel.SetActive(pause);
            if (!pause && _controlsPanel != null) _controlsPanel.SetActive(false);
        }

        public void ToggleBackpack(bool open)
        {
            if (_isPaused) return;
            SetBackpackVisible(open);
            Time.timeScale = open ? 0f : 1f;
            if (_fpc != null) _fpc.enabled = !open;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        void SetBackpackVisible(bool open)
        {
            if (_backpackOpen != open)
                AudioLibrary.Play2D("UI/ui_backpack_zip", 0.6f, 0.96f, 1.04f);
            _backpackOpen = open;
            if (open) RefreshBackpack();
            if (_backpackPanel != null) _backpackPanel.SetActive(open);
        }

        void RefreshBackpack()
        {
            if (_backpackQuestText == null || _backpackItemsText == null) return;

            var questSb = new StringBuilder();

            // Show tower repair progress when in TowerSite
            if (_repairController != null && SceneManager.GetActiveScene().name == "TowerSite")
            {
                questSb.AppendLine("<color=#F2A93B>— TOWER REPAIR —</color>");
                var stepNames = new[]
                {
                    "Refuel Generator",
                    "Connect Power Cable",
                    "Fix Short Circuit",
                    "Tune 142.8 MHz",
                    "Activate Tower"
                };
                int current = (int)_repairController.CurrentStep;
                for (int i = 0; i < stepNames.Length; i++)
                {
                    if (i < current)
                        questSb.AppendLine($"  <color=#6FB359>[X]</color> {stepNames[i]}");
                    else if (i == current)
                        questSb.AppendLine($"  <color=#F2A93B>[>]</color> {stepNames[i]}");
                    else
                        questSb.AppendLine($"  <color=#4A555A>[ ]</color> {stepNames[i]}");
                }
                questSb.AppendLine();
            }

            questSb.AppendLine("<color=#F2A93B>— KEY ITEMS —</color>");
            foreach (var (id, label) in QuestGearOrder)
            {
                bool has = (_inventory != null && _inventory.Has(id)) || id switch
                {
                    "torch" => QuestState.HasTorch,
                    "military_radio" => QuestState.HasRadio,
                    "fuse" => QuestState.HasFuse,
                    "fuel" => QuestState.HasFuel,
                    "power_cable" => QuestState.HasPowerCable,
                    _ => false
                };
                string badge = has ? "<color=#7AD68B>COLLECTED</color>" : "<color=#8E9BAE>MISSING</color>";
                questSb.AppendLine($"• {label,-22} {badge}");
            }
            _backpackQuestText.text = questSb.ToString().TrimEnd();

            var itemsSb = new StringBuilder();
            if (_inventory != null)
            {
                foreach (var kv in _inventory.Items)
                {
                    if (kv.Value <= 0) continue;
                    var data = _inventory.GetItemData(kv.Key);
                    if (data != null && (data.category == ItemCategory.Tool || data.category == ItemCategory.Quest))
                        continue;

                    string display = data != null && !string.IsNullOrEmpty(data.displayName) ? data.displayName : kv.Key;
                    string hint = kv.Key switch
                    {
                        "bandage"      => " [1]",
                        "med_pack"     => " [2]",
                        "energy_drink" => " [3]",
                        "island_feast" => " [4]",
                        _ => string.Empty
                    };
                    itemsSb.AppendLine($"• {display}{hint}  ×{kv.Value}");
                }
            }
            _backpackItemsText.text = itemsSb.Length > 0
                ? itemsSb.ToString().TrimEnd()
                : "No consumables or foraging ingredients carried yet.";

            if (_craftBandageButton != null && _craftBandageLabel != null)
            {
                int cloth = _inventory != null ? _inventory.GetCount("cloth_scrap") : 0;
                bool canCraft = cloth >= 2;
                _craftBandageButton.interactable = canCraft;
                _craftBandageLabel.text = canCraft
                    ? "CRAFT BANDAGE (2 Cloth Scrap)"
                    : $"CRAFT BANDAGE ({cloth}/2 Cloth Scrap)";
            }
        }

        void CraftBandageFromBackpack()
        {
            if (_inventory == null) return;
            if (_inventory.TryCraft("bandage"))
            {
                AudioLibrary.Play2D("Interactions/sfx_bandage_wrap", 0.75f);
                RefreshBackpack();
            }
        }

        void HandleDeath()
        {
            Time.timeScale = 1f;
            if (_backpackOpen) SetBackpackVisible(false);
            if (_isPaused) TogglePause(false);
            if (_fpc != null) _fpc.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (_deathPanel != null) _deathPanel.SetActive(true);
        }

        void RetryScene()
        {
            Time.timeScale = 1f;
            QuestState.HasSavedStats = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            QuestState.ResetAll();
            if (Application.CanStreamedLevelBeLoaded("MainMenu"))
                SceneManager.LoadScene("MainMenu");
            else
                SceneManager.LoadScene(0);
        }

        void BuildCanvas()
        {
            var canvasGo = new GameObject("GameFlowCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            // Pause Panel
            _pausePanel = CreatePanel(canvasGo.transform, "PausePanel", new Vector2(440f, 410f), GamoraPalette.HudPanel);
            CreateText(_pausePanel.transform, "PAUSED", new Vector2(0f, 148f), new Vector2(360f, 52f), 32, GamoraPalette.AccentAmber, true);
            CreateButton(_pausePanel.transform, "RESUME", new Vector2(0f, 70f), new Vector2(280f, 48f), GamoraPalette.HungerGreen, () => TogglePause(false));
            CreateButton(_pausePanel.transform, "CONTROLS", new Vector2(0f, 10f), new Vector2(280f, 48f), GamoraPalette.HudBarBg, () =>
            {
                if (_controlsPanel != null) _controlsPanel.SetActive(true);
            });
            CreateButton(_pausePanel.transform, "RESTART SCENE", new Vector2(0f, -50f), new Vector2(280f, 48f), GamoraPalette.HudBarBg, RetryScene);
            CreateButton(_pausePanel.transform, "MAIN MENU", new Vector2(0f, -110f), new Vector2(280f, 48f), GamoraPalette.HealthRed, ReturnToMainMenu);
            _pausePanel.SetActive(false);

            // Controls Modal
            _controlsPanel = CreatePanel(canvasGo.transform, "ControlsPanel", new Vector2(560f, 440f), GamoraPalette.HudPanel);
            CreateText(_controlsPanel.transform, "CONTROLS", new Vector2(0f, 170f), new Vector2(460f, 46f), 28, GamoraPalette.AccentAmber, true);
            CreateText(_controlsPanel.transform,
                "WASD / Mouse  —  Move & Look\n" +
                "Shift / Space  —  Sprint / Jump\n" +
                "E  —  Interact / Loot / Cook / Repair\n" +
                "F / R  —  Toggle Torch / Military Radio\n" +
                "Tab / I  —  Backpack & Key Items\n" +
                "1 / 2 / 3 / 4  —  Bandage / Med Pack / Energy Drink / Feast\n" +
                "Esc  —  Pause Menu",
                new Vector2(0f, 10f), new Vector2(500f, 250f), 18, GamoraPalette.HudText, false);
            CreateButton(_controlsPanel.transform, "BACK", new Vector2(0f, -158f), new Vector2(200f, 44f), GamoraPalette.HudBarBg, () => _controlsPanel.SetActive(false));
            _controlsPanel.SetActive(false);

            // Backpack / Inventory Overview Modal ([Tab] / [I]) — taller to fit Tower Repair section
            _backpackPanel = CreatePanel(canvasGo.transform, "BackpackPanel", new Vector2(700f, 580f), GamoraPalette.HudPanel);
            CreateText(_backpackPanel.transform, "BACKPACK & CRAFTING", new Vector2(0f, 248f), new Vector2(620f, 44f), 28, GamoraPalette.AccentAmber, true);
            CreateText(_backpackPanel.transform, "QUEST GEAR & PROGRESS", new Vector2(-165f, 196f), new Vector2(300f, 28f), 16, GamoraPalette.AccentAmber, true);
            CreateText(_backpackPanel.transform, "SUPPLIES & INGREDIENTS", new Vector2(165f, 196f), new Vector2(300f, 28f), 16, GamoraPalette.AccentAmber, true);
            _backpackQuestText = CreateLeftText(_backpackPanel.transform, "BackpackQuestList", new Vector2(-165f, 10f), new Vector2(300f, 300f), 16, GamoraPalette.HudText);
            _backpackItemsText = CreateLeftText(_backpackPanel.transform, "BackpackSupplyList", new Vector2(165f, 10f), new Vector2(300f, 300f), 16, GamoraPalette.HudText);
            (_craftBandageButton, _craftBandageLabel) = CreateButtonWithLabel(_backpackPanel.transform, "CRAFT BANDAGE (0/2 Cloth Scrap)", new Vector2(0f, -186f), new Vector2(380f, 44f), GamoraPalette.HungerGreen, CraftBandageFromBackpack);
            CreateButton(_backpackPanel.transform, "CLOSE [TAB / I]", new Vector2(0f, -244f), new Vector2(240f, 44f), GamoraPalette.HudBarBg, () => ToggleBackpack(false));
            _backpackPanel.SetActive(false);

            // Death / Game Over Panel
            _deathPanel = CreatePanel(canvasGo.transform, "DeathPanel", new Vector2(540f, 280f), GamoraPalette.HudPanel);
            CreateText(_deathPanel.transform, "YOU DID NOT SURVIVE", new Vector2(0f, 76f), new Vector2(480f, 52f), 30, GamoraPalette.HealthRed, true);
            CreateText(_deathPanel.transform, "Your vital signs dropped to zero on the island.", new Vector2(0f, 26f), new Vector2(480f, 36f), 18, GamoraPalette.HudText, false);
            CreateButton(_deathPanel.transform, "RETRY SCENE", new Vector2(-115f, -64f), new Vector2(200f, 48f), GamoraPalette.AccentAmber, RetryScene);
            CreateButton(_deathPanel.transform, "MAIN MENU", new Vector2(115f, -64f), new Vector2(200f, 48f), GamoraPalette.HudBarBg, ReturnToMainMenu);
            _deathPanel.SetActive(false);
        }

        static GameObject CreatePanel(Transform parent, string name, Vector2 size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = col;
            return go;
        }

        static void CreateText(Transform parent, string text, Vector2 pos, Vector2 size, float fontSize, Color col, bool bold)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text; tmp.fontSize = fontSize; tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center;
            if (bold) tmp.fontStyle = FontStyles.Bold;
        }

        static TMP_Text CreateLeftText(Transform parent, string name, Vector2 pos, Vector2 size, float fontSize, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize; tmp.color = col;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            return tmp;
        }

        static void CreateButton(Transform parent, string label, Vector2 pos, Vector2 size, Color bgCol, UnityEngine.Events.UnityAction onClick)
        {
            CreateButtonWithLabel(parent, label, pos, size, bgCol, onClick);
        }

        static (Button, TMP_Text) CreateButtonWithLabel(Transform parent, string label, Vector2 pos, Vector2 size, Color bgCol, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.AddComponent<Image>().color = bgCol;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => AudioLibrary.Play2D("UI/ui_button_click", 0.55f, 0.97f, 1.03f));
            btn.onClick.AddListener(onClick);
            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(go.transform, false);
            var lrt = labelGo.AddComponent<RectTransform>();
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = Vector2.zero; lrt.sizeDelta = size;
            var tmp = labelGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label; tmp.fontSize = 18; tmp.color = GamoraPalette.HudText;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            return (btn, tmp);
        }
    }
}
