using UnityEngine;
using UnityEngine.InputSystem;

namespace Gamora.Core
{
    public sealed class DisplayMode : MonoBehaviour
    {
        const string Preference = "LastSignal.Fullscreen";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            var settings = new GameObject("Display shortcuts");
            DontDestroyOnLoad(settings);
            settings.AddComponent<DisplayMode>();
            if (PlayerPrefs.HasKey(Preference))
                Apply(PlayerPrefs.GetInt(Preference) != 0);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f11Key.wasPressedThisFrame)
                Toggle();
        }

        public static void Toggle()
        {
            bool fullscreen = Screen.fullScreenMode == FullScreenMode.Windowed;
            Apply(fullscreen);
            PlayerPrefs.SetInt(Preference, fullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        static void Apply(bool fullscreen)
        {
            Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }
    }
}
