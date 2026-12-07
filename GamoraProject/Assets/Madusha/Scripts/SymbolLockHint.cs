using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Clear on-screen help when the player stands near the stone lock:
    /// - not powered yet: how many crystals are lit and what to do
    /// - powered: the code from Kumara's note (as pictures) and what each dial shows now (green = right)
    /// (Not used any more - the puzzle is solved without on-screen help. Kept so nothing breaks.)
    /// </summary>
    public class SymbolLockHint : MonoBehaviour
    {
        public SymbolLock lockRef;
        public float showDistance = 7f;
        Transform _player; bool _showing;
        string[] _now = new string[4]; bool[] _ok = new bool[4];

        void Start()
        {
            var p = FindAnyObjectByType<Gamora.Player.PlayerStats>();
            if (p) _player = p.transform;
        }

        void Update()
        {
            if (lockRef == null || _player == null) return;
            bool near = !lockRef.Solved && (_player.position - transform.position).sqrMagnitude < showDistance * showDistance;
            var fx = MadushaScreenFX.I;
            if (!near || fx.NoteOpen)
            {
                if (_showing) { fx.ClearHint(); _showing = false; }
                return;
            }
            _showing = true;

            if (!lockRef.Powered)
            {
                int lit = lockRef.door != null ? lockRef.door.LitCount : 0;
                int total = lockRef.door != null ? lockRef.door.Total : 3;
                fx.SetHint($"STONE LOCK  -  it's dead.\nGo back and touch the {total} small glowing crystals hidden on the tunnel walls  ({lit}/{total} lit)");
                return;
            }

            int n = Mathf.Min(4, lockRef.dials != null ? lockRef.dials.Length : 0);
            for (int i = 0; i < 4; i++)
            {
                _now[i] = i < n && lockRef.dials[i] ? lockRef.dials[i].Current : "";
                _ok[i] = i < lockRef.code.Length && _now[i] == lockRef.code[i];
            }
            var known = MadushaJournal.KnownCode;
            if (known != null)
                fx.SetHint("Look at a dial and press [E] to turn it. Match the code, left to right.   [J] Journal",
                           "CODE (Kumara's note):", lockRef.code, "DIALS NOW:", _now, _ok);
            else
                fx.SetHint("Turn the dials with [E]. You need the right order...\nKumara wrote it down. His body lies in the jungle, just outside the cave.",
                           null, null, "DIALS NOW:", _now, null);
        }

        void OnDisable() { if (_showing && MadushaScreenFX.Exists) MadushaScreenFX.I.ClearHint(); _showing = false; }
    }
}
