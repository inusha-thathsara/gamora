using UnityEngine;

namespace Gamora.World
{
    public interface IInteractable
    {
        string PromptText { get; }
        void Interact(GameObject interactor);
    }
}
