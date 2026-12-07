using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.UI
{
    /// <summary>
    /// Automatically attaches Pause ([Esc]), Controls Reference, and Death/Retry overlays
    /// to every gameplay scene so all 5 island scenes share consistent menu controls.
    /// </summary>
    public class GameFlowOverlay : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttachToGameplayScene()
        {
            if (SceneManager.GetActiveScene().name == "MainMenu") return;
            if (FindAnyObjectByType<PlayerStats>() == null) return;
            if (FindAnyObjectByType<GameFlowOverlay>() != null) return;

            var go = new GameObject("GameFlowOverlay");
            go.AddComponent<GameFlowOverlay>();
        }

        PlayerStats _stats;
        FirstPersonController _fpc;
        GameObject _pausePanel;
        GameObject _controlsPanel;
        GameObject _deathPanel;
        bool _isPaused;
        bool _hasCheckpointRespawn;

        void Awake()
        {
            _stats = FindAnyObjectByType<PlayerStats>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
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
        }

        void OnDisable()
        {
            Time.timeScale = 1f;
            if (_stats != null && !_hasCheckpointRespawn)
                _stats.OnPlayerDied -= HandleDeath;
        }

        void Update()
        {
            if (_stats != null && _stats.IsDead) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                TogglePause(!_isPaused);
        }

        public void TogglePause(bool pause)
        {
            _isPaused = pause;
            Time.timeScale = pause ? 0f : 1f;
            if (_fpc != null) _fpc.enabled = !pause;
            Cursor.lockState = pause ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = pause;
            if (_pausePanel != null) _pausePanel.SetActive(pause);
            if (!pause && _controlsPanel != null) _controlsPanel.SetActive(false);
        }

        void HandleDeath()
        {
            Time.timeScale = 1f;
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
            _controlsPanel = CreatePanel(canvasGo.transform, "ControlsPanel", new Vector2(560f, 420f), GamoraPalette.HudPanel);
            CreateText(_controlsPanel.transform, "CONTROLS", new Vector2(0f, 160f), new Vector2(460f, 46f), 28, GamoraPalette.AccentAmber, true);
            CreateText(_controlsPanel.transform,
                "WASD / Mouse  —  Move & Look\n" +
                "Shift / Space  —  Sprint / Jump\n" +
                "E  —  Interact / Loot / Cook / Repair\n" +
                "F  —  Toggle Torch\n" +
                "R  —  Toggle Military Radio\n" +
                "1 / 2 / 3 / 4  —  Bandage / Med Pack / Energy Drink / Feast\n" +
                "Esc  —  Pause Menu",
                new Vector2(0f, 10f), new Vector2(490f, 230f), 19, GamoraPalette.HudText, false);
            CreateButton(_controlsPanel.transform, "BACK", new Vector2(0f, -148f), new Vector2(200f, 44f), GamoraPalette.HudBarBg, () => _controlsPanel.SetActive(false));
            _controlsPanel.SetActive(false);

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

        static void CreateButton(Transform parent, string label, Vector2 pos, Vector2 size, Color bgCol, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.AddComponent<Image>().color = bgCol;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateText(go.transform, label, Vector2.zero, size, 18, GamoraPalette.HudText, true);
        }
    }
}
