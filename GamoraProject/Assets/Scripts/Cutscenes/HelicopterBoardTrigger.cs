using UnityEngine;
using Gamora.World;

namespace Gamora.Cutscenes
{
    /// <summary>
    /// Trigger placed inside the helicopter. Player presses [E] to board and escape.
    /// Kept in its own file so Unity can resolve the script reference correctly.
    /// </summary>
    public class HelicopterBoardTrigger : MonoBehaviour, IInteractable
    {
        HelicopterFinaleController _controller;
        bool _ready;

        public string PromptText => _ready ? "Board Rescue Helicopter — Escape Island" : "Helicopter Descending...";

        public void SetReady(bool ready, HelicopterFinaleController controller)
        {
            _ready = ready;
            _controller = controller;
        }

        public void Interact(GameObject interactor)
        {
            if (_ready && _controller != null)
                _controller.BoardAndEscape();
        }
    }
}
