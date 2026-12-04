using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Stone lock with 4 dials on the fuse door. It is dark until the 3 crystals are lit (Power()).
    /// When powered and the dials show the code (left to right), the door opens.
    /// </summary>
    public class SymbolLock : MonoBehaviour
    {
        public SymbolDial[] dials;
        public string[] code = { "Eye", "Moon", "Triangle", "Sun" };
        public CrystalDoor door;
        public bool Powered { get; private set; }
        public bool Solved { get; private set; }

        void Start() { foreach (var d in dials) if (d) { d.owner = this; d.SetGlow(0.05f); } }

        public void Power()
        {
            Powered = true;
            foreach (var d in dials) if (d) d.SetGlow(2.5f);
            JungleAmbience.I?.PlayChime();
            MadushaScreenFX.I.Message("The carved symbols on the stone lock begin to glow...", 3f);
            JungleObjectives.I?.OnLockPowered();
            DialChanged();
        }

        public void DialChanged()
        {
            if (Solved) return;
            if (!Powered) { MadushaScreenFX.I.Message("The symbols are dark and dead. Something must wake this lock...", 2.5f); return; }
            for (int i = 0; i < dials.Length && i < code.Length; i++)
                if (dials[i] == null || dials[i].Current != code[i]) return;
            Solved = true;
            MadushaScreenFX.I.Message("*CLUNK* The symbols lock into place!", 2.5f);
            if (door != null) door.OpenDoor();
        }
    }
}
