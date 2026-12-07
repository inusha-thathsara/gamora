using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Walk into the trigger -> fade out -> load the next scene (e.g. "ArmyCamp").
    /// Optional: require an item first (e.g. "fuse"), otherwise show a hint and don't leave.
    /// Put on an empty object with a Box Collider (Is Trigger ON) at the end of the jungle path.
    /// </summary>
    public class SceneExit : MonoBehaviour
    {
        public string sceneName = "ArmyCamp";
        public string requiredItem = "fuse";
        [TextArea] public string missingMessage = "Something in the cave could fix the radio tower... I should look there first.";
        public string leavingMessage = "";

        bool _leaving;

        void OnTriggerEnter(Collider other)
        {
            if (_leaving) return;
            var inv = other.GetComponentInParent<Inventory.Inventory>();
            if (inv == null) return;
            bool hasRequired = string.IsNullOrEmpty(requiredItem)
                || inv.Has(requiredItem)
                || (requiredItem == "fuse" && QuestState.HasFuse);
            if (!hasRequired)
            {
                MadushaScreenFX.I.Message(missingMessage, 3f);
                return;
            }
            QuestState.SavePlayerState(inv, other.GetComponentInParent<PlayerStats>());
            StartCoroutine(Leave(other.GetComponentInParent<FirstPersonController>()));
        }

        IEnumerator Leave(FirstPersonController move)
        {
            _leaving = true;
            if (move) move.enabled = false;
            if (!string.IsNullOrEmpty(leavingMessage)) MadushaScreenFX.I.Message(leavingMessage, 1.5f);
            yield return MadushaScreenFX.I.FadeTo(1f, 1.2f);
            if (Application.CanStreamedLevelBeLoaded(sceneName)) SceneManager.LoadScene(sceneName);
            else
            {
                Debug.LogWarning($"Scene '{sceneName}' is not in Build Settings.");
                yield return MadushaScreenFX.I.FadeTo(0f, 0.5f);
                if (move) move.enabled = true; _leaving = false;
            }
        }
    }
}
