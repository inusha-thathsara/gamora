using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.World
{
    /// <summary>
    /// Gates the Beach -> Jungle exit until the player has looted the Torch.
    /// </summary>
    public class JungleEntranceGate : MonoBehaviour
    {
        [SerializeField] string requiredItemId = "torch";
        [SerializeField] string jungleSceneName = "Jungle";

        public event Action<string> OnGateMessage;

        void Awake()
        {
            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                box.isTrigger = true;
                box.size = new Vector3(Mathf.Max(box.size.x, 36f), Mathf.Max(box.size.y, 6f), Mathf.Max(box.size.z, 8f));
            }
        }

        void OnTriggerEnter(Collider other)
        {
            var inv = other.GetComponentInParent<Inventory.Inventory>();
            if (inv == null) return;

            if (!inv.Has(requiredItemId))
            {
                OnGateMessage?.Invoke("It's too dark ahead — search the beach crates for a Torch.");
                return;
            }

            QuestState.SavePlayerState(inv, other.GetComponentInParent<PlayerStats>());

            if (!string.IsNullOrEmpty(jungleSceneName) && Application.CanStreamedLevelBeLoaded(jungleSceneName))
                SceneManager.LoadScene(jungleSceneName);
            else
                OnGateMessage?.Invoke("Jungle path unlocked! (Jungle scene not added to Build Settings yet.)");
        }
    }
}
