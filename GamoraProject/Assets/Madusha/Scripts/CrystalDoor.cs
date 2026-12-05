using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// A rock door that sinks into the floor once all its PuzzleCrystals are lit.
    /// </summary>
    public class CrystalDoor : MonoBehaviour
    {
        public List<PuzzleCrystal> crystals = new();
        [Tooltip("If set, lighting the crystals only powers this lock; the lock code opens the door.")]
        public SymbolLock symbolLock;
        public float sinkDepth = 7f;
        public float openTime = 3.5f;

        public int LitCount { get; private set; }
        public bool IsOpen { get; private set; }
        public int Total => crystals.Count;

        public void CrystalLit(PuzzleCrystal c)
        {
            LitCount = 0; foreach (var x in crystals) if (x != null && x.IsLit) LitCount++;
            JungleObjectives.I?.OnCrystalLit(LitCount, Total);
            if (LitCount >= Total && !IsOpen)
            {
                if (symbolLock != null) symbolLock.Power();
                else OpenDoor();
            }
            else MadushaScreenFX.I.Message($"The crystal hums... ({LitCount}/{Total})", 2f);
        }

        public void OpenDoor() { if (!IsOpen) StartCoroutine(Open()); }

        IEnumerator Open()
        {
            IsOpen = true;
            JungleAmbience.I?.PlayRumble();
            MadushaScreenFX.I.Message("A deep rumble... the rock wall is moving!", 2.5f);
            Vector3 start = transform.position, end = start + Vector3.down * sinkDepth;
            for (float t = 0; t < openTime; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(start, end, t / openTime) + Random.insideUnitSphere * 0.04f;
                yield return null;
            }
            transform.position = end;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            JungleObjectives.I?.OnDoorOpened();
        }
    }
}
