using UnityEngine;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>[E] Read a note. The game pauses while the note is open; press E or Esc to close.</summary>
    public class NotePickup : MonoBehaviour, IInteractable
    {
        public string title = "Torn page";
        [TextArea(4, 12)] public string body = "...";
        bool _read;
        public string PromptText => _read ? "Read again" : "Read note";

        public void Interact(GameObject interactor)
        {
            if (MadushaScreenFX.I.NoteBlocksInteract) return;
            _read = true;
            MadushaScreenFX.I.ShowNote(title, body);
        }
    }
}
