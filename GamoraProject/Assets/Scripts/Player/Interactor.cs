using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Gamora.World;

namespace Gamora.Player
{
    /// <summary>
    /// Raycasts from the player camera and interacts on [E].
    /// </summary>
    public class Interactor : MonoBehaviour
    {
        [SerializeField] Transform rayOrigin;
        [SerializeField] float interactDistance = 3f;
        [SerializeField] LayerMask interactMask = ~0;

        public event Action<string> OnPromptChanged;

        IInteractable _current;
        string _lastPrompt;

        void Awake()
        {
            if (rayOrigin == null && Camera.main != null)
                rayOrigin = Camera.main.transform;
        }

        void Update()
        {
            if (CrateLock.CapturesInput)
            {
                if (!string.IsNullOrEmpty(_lastPrompt))
                {
                    _lastPrompt = string.Empty;
                    OnPromptChanged?.Invoke(_lastPrompt);
                }
                return;
            }
            if (rayOrigin == null) return;

            _current = null;
            if (Physics.Raycast(rayOrigin.position, rayOrigin.forward, out var hit, interactDistance, interactMask))
                _current = hit.collider.GetComponentInParent<IInteractable>();

            string prompt = _current != null ? $"[E] {_current.PromptText}" : string.Empty;
            if (prompt != _lastPrompt)
            {
                _lastPrompt = prompt;
                OnPromptChanged?.Invoke(prompt);
            }

            if (_current != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                _current.Interact(gameObject);
        }
    }
}
