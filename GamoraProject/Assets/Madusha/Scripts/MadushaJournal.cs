using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>Every note the player has read. Press [J] to read them again at any time.</summary>
    public static class MadushaJournal
    {
        public class Entry { public string title, body; public string[] symbols; }
        static readonly List<Entry> _notes = new();
        public static IReadOnlyList<Entry> Notes => _notes;
        public static int Count => _notes.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => _notes.Clear();

        /// <summary>New Game: the next player starts with an empty journal.</summary>
        public static void Clear() => _notes.Clear();

        /// <summary>Adds the note (once). Returns true if it was new.</summary>
        public static bool Add(string title, string body, string[] symbols)
        {
            foreach (var n in _notes) if (n.title == title && n.body == body) return false;
            _notes.Add(new Entry { title = title, body = body, symbols = symbols });
            return true;
        }

        /// <summary>The lock code, once the player has read a note that has symbols on it.</summary>
        public static string[] KnownCode
        {
            get { foreach (var n in _notes) if (n.symbols != null && n.symbols.Length > 0) return n.symbols; return null; }
        }

        public static int IndexOf(string title, string body)
        {
            for (int i = 0; i < _notes.Count; i++) if (_notes[i].title == title && _notes[i].body == body) return i;
            return -1;
        }
    }
}
