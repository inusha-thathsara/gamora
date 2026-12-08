using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace Gamora.Madusha
{
    /// <summary>
    /// The team's pause menu showed its CONTROLS page on top of the pause buttons (both see-through, so the text
    /// overlapped). At runtime this hides the pause buttons while the controls page is open and makes the page solid.
    /// Their script is not changed - only the two panels it built are shown / hidden.
    /// </summary>
    public class PauseMenuFix : MonoBehaviour
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        MonoBehaviour _overlay; FieldInfo _pauseF, _controlsF; CanvasGroup _pauseGroup; bool _styled;

        void Start()
        {
            var t = System.Type.GetType("Gamora.UI.GameFlowOverlay, Assembly-CSharp");
            if (t == null) { enabled = false; return; }
            _overlay = FindAnyObjectByType(t) as MonoBehaviour;
            _pauseF = t.GetField("_pausePanel", F); _controlsF = t.GetField("_controlsPanel", F);
            if (_overlay == null || _pauseF == null || _controlsF == null) enabled = false;
        }

        void LateUpdate()
        {
            if (_overlay == null || _pauseF == null || _controlsF == null)
            {
                var t = System.Type.GetType("Gamora.UI.GameFlowOverlay, Assembly-CSharp");
                if (t != null && _overlay == null) _overlay = FindAnyObjectByType(t) as MonoBehaviour;
                if (_overlay == null || _pauseF == null || _controlsF == null) return;
            }
            var pause = _pauseF.GetValue(_overlay) as GameObject;
            var controls = _controlsF.GetValue(_overlay) as GameObject;
            if (pause == null || controls == null) return;
            if (!_styled)
            {
                _styled = true;
                var img = controls.GetComponent<Image>();
                if (img != null) { var c = img.color; c.a = 0.97f; img.color = c; }
                _pauseGroup = pause.GetComponent<CanvasGroup>();
                if (_pauseGroup == null) _pauseGroup = pause.AddComponent<CanvasGroup>();   // (Unity objects can't use ??)
            }
            bool showControls = controls.activeSelf;
            if (_pauseGroup == null) return;
            _pauseGroup.alpha = showControls ? 0f : 1f;
            _pauseGroup.interactable = _pauseGroup.blocksRaycasts = !showControls;
            if (showControls) controls.transform.SetAsLastSibling();
        }
    }
}
