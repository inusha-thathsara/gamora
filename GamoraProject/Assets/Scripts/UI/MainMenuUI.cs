using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Gamora.Core;

namespace Gamora.UI
{
    /// <summary>
    /// Drives MainMenu.unity: slow orbital beach backdrop camera, Start Game, Controls, and Quit.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] Transform backdropCamera;
        [SerializeField] GameObject controlsPanel;
        [SerializeField] Button playButton;
        [SerializeField] Button controlsButton;
        [SerializeField] Button closeControlsButton;
        [SerializeField] Button quitButton;
        [SerializeField] string firstLevelScene = "Beach";

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            QuestState.ResetAll();

            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
            if (controlsButton != null) controlsButton.onClick.AddListener(() =>
            {
                AudioLibrary.Play2D("UI/ui_button_click", 0.55f);
                if (controlsPanel != null) controlsPanel.SetActive(true);
            });
            if (closeControlsButton != null) closeControlsButton.onClick.AddListener(() =>
            {
                AudioLibrary.Play2D("UI/ui_button_click", 0.55f);
                if (controlsPanel != null) controlsPanel.SetActive(false);
            });
            if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);

            var ocean = AudioLibrary.Load("Ambient/amb_ocean_waves");
            if (ocean != null)
            {
                var amb = gameObject.AddComponent<AudioSource>();
                amb.clip = ocean;
                amb.loop = true;
                amb.spatialBlend = 0f;
                amb.volume = 0.28f;
                amb.Play();
            }
        }

        void Update()
        {
            if (backdropCamera != null)
                backdropCamera.RotateAround(new Vector3(0f, 2f, 5f), Vector3.up, 3.5f * Time.deltaTime);
        }

        public void OnPlayClicked()
        {
            AudioLibrary.Play2D("UI/ui_button_click", 0.55f);
            QuestState.ResetAll();
            if (Application.CanStreamedLevelBeLoaded(firstLevelScene))
                SceneManager.LoadScene(firstLevelScene);
            else
                Debug.LogError($"Scene '{firstLevelScene}' is not in Build Settings.");
        }

        public void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
