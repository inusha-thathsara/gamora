using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;

namespace Gamora.World
{
    /// <summary>
    /// Leads from Army Camp to Tower Site before the distress signal is sent.
    /// </summary>
    public class TowerEntranceGate : MonoBehaviour
    {
        [SerializeField] string towerSceneName = "TowerSite";

        public event Action<string> OnGateMessage;

        void OnTriggerEnter(Collider other)
        {
            if (QuestState.TowerActivated) return;

            var inv = other.GetComponentInParent<Inventory.Inventory>();
            if (inv == null) return;

            bool hasFuel = inv.Has("fuel") || QuestState.HasFuel;
            bool hasCable = inv.Has("power_cable") || QuestState.HasPowerCable;

            if (!hasFuel || !hasCable)
            {
                string missing = (!hasFuel && !hasCable)
                    ? "Fuel Can and Power Cable"
                    : (!hasFuel ? "Fuel Can" : "Power Cable");
                OnGateMessage?.Invoke($"Search the Army Camp Supply Shed for the {missing} before heading to the Tower Site.");
                return;
            }

            QuestState.SavePlayerState(inv, other.GetComponentInParent<Player.PlayerStats>());

            if (!string.IsNullOrEmpty(towerSceneName) && Application.CanStreamedLevelBeLoaded(towerSceneName))
                SceneManager.LoadScene(towerSceneName);
            else
                OnGateMessage?.Invoke("Tower Site trail unlocked! (Press [T] to test the Timed Storm Helicopter Finale here.)");
        }
    }
}
