using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Stone lock with 4 dials on the fuse door. It is dead until 3 crystal shards are placed in it
    /// ([E] on the lock while carrying shards). When powered and the dials show the code (left to right), the door opens.
    /// </summary>
    public class SymbolLock : MonoBehaviour
    {
        public SymbolDial[] dials;
        public string[] code = { "Eye", "Moon", "Triangle", "Sun" };
        public CrystalDoor door;
        public int shardsNeeded = 3;
        public bool Powered { get; private set; }
        public bool Solved { get; private set; }
        public int Inserted { get; private set; }

        void Start() { foreach (var d in dials) if (d) { d.owner = this; d.SetGlow(0.05f); } }

        Gamora.Inventory.Inventory Inv(GameObject who)
        {
            var inv = who != null ? who.GetComponent<Gamora.Inventory.Inventory>() : null;
            return inv != null ? inv : FindAnyObjectByType<Gamora.Inventory.Inventory>();
        }

        public string UnpoweredPrompt
        {
            get
            {
                var inv = Inv(null);
                bool has = inv != null && inv.GetCount("crystal_shard") > 0;
                return has ? $"Place crystal shard  ({Inserted}/{shardsNeeded})" : $"Empty crystal slots  ({Inserted}/{shardsNeeded})";
            }
        }

        /// <summary>[E] on the dead lock: puts in every crystal shard the player carries.</summary>
        public void TryInsertShards(GameObject who)
        {
            if (Powered) return;
            var inv = Inv(who);
            int have = inv != null ? inv.GetCount("crystal_shard") : 0;
            if (have <= 0)
            {
                MadushaScreenFX.I.Message($"There are {shardsNeeded} empty slots in the stone. Something that glows must fit in them...", 3f);
                return;
            }
            int put = Mathf.Min(have, shardsNeeded - Inserted);
            inv.Remove("crystal_shard", put);
            Inserted += put;
            JungleAmbience.I?.PlayCrystalCrackAt(transform.position);
            if (Inserted >= shardsNeeded) Power();
            else MadushaScreenFX.I.Message($"The shard clicks into the stone and glows faintly... ({Inserted}/{shardsNeeded})", 2.5f);
        }

        public void Power()
        {
            Powered = true;
            foreach (var d in dials) if (d) d.SetGlow(2.5f);
            JungleAmbience.I?.PlayChime();
            MadushaScreenFX.I.Message("The carved symbols on the stone lock begin to glow...", 3f);
            JungleObjectives.I?.OnLockPowered();
        }

        public void DialChanged()
        {
            if (Solved || !Powered) return;
            for (int i = 0; i < dials.Length && i < code.Length; i++)
                if (dials[i] == null || dials[i].Current != code[i]) return;
            Solved = true;
            MadushaScreenFX.I.Message("*CLUNK* The symbols lock into place!", 2.5f);
            if (door != null) door.OpenDoor();
        }
    }
}
