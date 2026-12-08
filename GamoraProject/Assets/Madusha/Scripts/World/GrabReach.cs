using UnityEngine;
using UnityEngine.InputSystem;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// A small, natural hand movement whenever the player presses [E] on something (pick up, open, read, turn, hit):
    /// the arms reach forward, "grab" with a little dip and pull back.
    /// Works on top of the team's FirstPersonHands (adds an offset after its own animation), without changing it.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // our LateUpdate runs BEFORE FirstPersonHands' LateUpdate, so a held torch follows the hand
    public class GrabReach : MonoBehaviour
    {
        public float duration = 0.45f;
        public float reachForward = 0.14f, reachDown = 0.05f, pitch = 12f;

        Transform _root, _rightArm; Interactor _interactor; string _prompt = ""; float _t = -1f;

        void Start()
        {
            _interactor = FindAnyObjectByType<Interactor>();
            if (_interactor != null) _interactor.OnPromptChanged += OnPrompt;
        }

        void OnDestroy() { if (_interactor != null) _interactor.OnPromptChanged -= OnPrompt; }
        void OnPrompt(string p) => _prompt = p ?? "";

        /// <summary>Call to play the reach from code (e.g. when a crystal is hit).</summary>
        public void Play() => _t = 0f;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame && _prompt.Length > 0 && Time.timeScale > 0f) Play();
        }

        void LateUpdate()
        {
            if (_t < 0f) return;
            if (_root == null) _root = transform.Find("FirstPersonHands_Root");
            if (_root == null && _rightArm == null) _rightArm = transform.Find("Right First-Person Arm");
            var target = _root != null ? _root : _rightArm;
            if (target == null) { _t = -1f; return; }

            _t += Time.deltaTime;
            float k = _t / duration;
            if (k >= 1f) { _t = -1f; return; }
            float reach = Mathf.Sin(k * Mathf.PI);                       // out and back
            float grab = Mathf.Max(0f, Mathf.Sin(k * Mathf.PI * 2f));    // little dip at the far point
            target.localPosition += new Vector3(0.015f * reach, -reachDown * (reach * 0.4f + grab * 0.6f), reachForward * reach);
            target.localRotation *= Quaternion.Euler(-pitch * reach + 6f * grab, 0f, 3f * reach);
        }
    }
}
