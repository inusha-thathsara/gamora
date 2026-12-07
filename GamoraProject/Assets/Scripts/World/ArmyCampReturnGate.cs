using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.World
{
    /// <summary>
    /// South trail exit on TowerSite.unity leading back down to ArmyCamp.unity once the tower is activated.
    /// </summary>
    public class ArmyCampReturnGate : MonoBehaviour
    {
        [SerializeField] string armyCampSceneName = "ArmyCamp";

        public event Action<string> OnGateMessage;

        void OnTriggerEnter(Collider other)
        {
            var inv = other.GetComponentInParent<Inventory.Inventory>();
            if (inv == null) return;

            if (!QuestState.TowerActivated)
            {
                OnGateMessage?.Invoke("Complete the 5-step Tower Repair and activate the signal before descending!");
                return;
            }

            QuestState.SavePlayerState(inv, other.GetComponentInParent<PlayerStats>());

            if (!string.IsNullOrEmpty(armyCampSceneName) && Application.CanStreamedLevelBeLoaded(armyCampSceneName))
                SceneManager.LoadScene(armyCampSceneName);
            else
                OnGateMessage?.Invoke("ArmyCamp scene is missing from Build Settings.");
        }
    }
}
