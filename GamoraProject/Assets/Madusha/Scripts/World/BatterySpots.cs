using System.Collections.Generic;
using UnityEngine;
using Gamora.Core;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// The torch only lasts ~2.5 minutes per battery, so spare batteries are hidden around the island:
    /// 3 in the Jungle / cave and 2 in the Army Camp by day (the camp at night has its own 2).
    /// They sit next to things you visit anyway (camp spots, notes, crates, the cooking fire), the same places every
    /// game, picked up with [E] and used from the bag ([Tab] -> [U]).
    /// </summary>
    public class BatterySpots : MonoBehaviour
    {
        void Start()
        {
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene == "ArmyCamp" && QuestState.TowerActivated) return;        // the night has its own batteries
            int want = scene == "Jungle" ? 3 : 2;
            // candidate spots: things the player walks up to
            var spots = new List<Transform>();
            if (scene == "Jungle")
            {
                foreach (var m in FindObjectsByType<RestSpot>()) spots.Add(m.transform);
                foreach (var m in FindObjectsByType<CookingStation>()) spots.Add(m.transform);
                foreach (var m in FindObjectsByType<NotePickup>()) spots.Add(m.transform);
                foreach (var m in FindObjectsByType<MadushaPickup>()) spots.Add(m.transform);
            }
            else foreach (var m in FindObjectsByType<LootContainer>()) spots.Add(m.transform);
            if (spots.Count == 0) return;
            // the same spots every game: spread out, chosen in a fixed order
            spots.Sort((a, b) => a.position.x != b.position.x ? a.position.x.CompareTo(b.position.x) : a.position.z.CompareTo(b.position.z));
            var picked = new List<Vector3>();
            float step = spots.Count / (float)want;
            for (int i = 0; i < want && picked.Count < want; i++)
            {
                var t = spots[Mathf.Clamp(Mathf.FloorToInt(i * step + step * 0.5f), 0, spots.Count - 1)];
                var side = Quaternion.Euler(0f, 37f + i * 71f, 0f) * Vector3.forward;
                var at = t.position + side * 1.3f;
                if (!StoryFX.Ground(at + Vector3.up * 2f, out var g, out _, 6f)) g = t.position;
                bool close = false; foreach (var p in picked) if ((p - g).sqrMagnitude < 9f) close = true;
                if (close) continue;
                picked.Add(g);
                var go = new GameObject("SpareBattery"); go.transform.position = g + Vector3.up * 0.05f;
                go.AddComponent<CampBattery>();
            }
        }
    }
}
