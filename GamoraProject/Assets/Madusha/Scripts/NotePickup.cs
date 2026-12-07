using UnityEngine;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// [E] Read a note. The game pauses while the note is open; press E or Esc to close.
    /// Every note read is kept in the journal: press [J] any time to read it again.
    /// If `symbols` is set (e.g. the lock code), the note also SHOWS those symbols as pictures.
    /// </summary>
    public class NotePickup : MonoBehaviour, IInteractable
    {
        public string title = "Torn page";
        [TextArea(4, 12)] public string body = "...";
        [Tooltip("Optional symbol pictures shown on the note, in order (Eye, Moon, Triangle, Sun, Cross, Wave).")]
        public string[] symbols;
        bool _read;
        public string PromptText => _read ? "Read again" : "Read note";

        public void Interact(GameObject interactor)
        {
            var fx = MadushaScreenFX.I;
            if (fx.NoteBlocksInteract || MadushaInventoryUI.IsOpenNow) return;
            _read = true;
            bool isNew = MadushaJournal.Add(title, body, symbols);
            if (isNew) JungleObjectives.I?.OnNoteRead();
            fx.ShowNote(title, body, symbols, isNew ? "Saved to your journal  -  press [J] any time to read it again" : null);
        }
    }
}
