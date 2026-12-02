using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gamora.World
{
    /// <summary>
    /// Gates the Beach -> Jungle exit until the player has looted the Torch.
    /// </summary>
    public class JungleEntranceGate : MonoBehaviour
    {
        [SerializeField] string requiredItemId = "torch";
        [SerializeField] string jungleSceneName = "";

        public event Action<string> OnGateMessage;

        void OnTriggerEnter(Collider other)
        {
            var inv = other.GetComponent<Inventory.Inventory>();
            if (inv == null) return;

            if (!inv.Has(requiredItemId))
            {
                OnGateMessage?.Invoke("It's too dark ahead — search the beach crates for a Torch.");
                return;
            }

            if (!string.IsNullOrEmpty(jungleSceneName) && Application.CanStreamedLevelBeLoaded(jungleSceneName))
                SceneManager.LoadScene(jungleSceneName);
            else
                OnGateMessage?.Invoke("Jungle path unlocked! (Jungle scene not added to Build Settings yet.)");
        }
    }
}
