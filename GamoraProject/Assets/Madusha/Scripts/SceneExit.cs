using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// Walk into the trigger or press [E] on the wooden exit door -> swing door open -> fade out -> load the next scene.
    /// Optional: require an item first (e.g. "fuse"), otherwise show a hint and don't leave.
    /// </summary>
    public class SceneExit : MonoBehaviour, IInteractable
    {
        public string sceneName = "ArmyCamp";
        public string requiredItem = "fuse";
        [TextArea] public string missingMessage = "Something in the cave could fix the radio tower... I should look there first.";
        public string leavingMessage = "";

        [Header("Wooden Door (Optional)")]
        public Transform doorPivot;
        public Collider doorBlockingCollider;
        public float doorOpenAngle = -95f;
        public string interactPrompt = "Open Wooden Door (Exit to Army Camp)";

        bool _leaving;

        public string PromptText => string.IsNullOrEmpty(interactPrompt) ? "Open Exit Door" : interactPrompt;

        public void Interact(GameObject interactor)
        {
            if (_leaving || interactor == null) return;
            TryLeave(interactor.GetComponentInParent<Inventory.Inventory>(),
                     interactor.GetComponentInParent<PlayerStats>(),
                     interactor.GetComponentInParent<FirstPersonController>());
        }

        void Awake()
        {
            if (doorPivot != null) return;

            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                box.isTrigger = true;
                box.size = new Vector3(Mathf.Max(box.size.x, 8f), Mathf.Max(box.size.y, 5f), Mathf.Max(box.size.z, 8f));
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (_leaving) return;
            var inv = other.GetComponentInParent<Inventory.Inventory>();
            if (inv == null) return;
            TryLeave(inv, other.GetComponentInParent<PlayerStats>(), other.GetComponentInParent<FirstPersonController>());
        }

        void TryLeave(Inventory.Inventory inv, PlayerStats stats, FirstPersonController move)
        {
            if (_leaving || inv == null) return;
            bool hasRequired = string.IsNullOrEmpty(requiredItem)
                || inv.Has(requiredItem)
                || (requiredItem == "fuse" && QuestState.HasFuse);
            if (!hasRequired)
            {
                MadushaScreenFX.I.Message(missingMessage, 3f);
                return;
            }
            QuestState.SavePlayerState(inv, stats);
            StartCoroutine(Leave(move));
        }

        IEnumerator Leave(FirstPersonController move)
        {
            _leaving = true;
            if (move) move.enabled = false;
            if (doorBlockingCollider != null) doorBlockingCollider.enabled = false;
            if (!string.IsNullOrEmpty(leavingMessage)) MadushaScreenFX.I.Message(leavingMessage, 1.5f);

            if (doorPivot != null)
            {
                Quaternion startRot = doorPivot.localRotation;
                Quaternion endRot = startRot * Quaternion.Euler(0f, doorOpenAngle, 0f);
                float t = 0f;
                while (t < 0.45f)
                {
                    t += Time.deltaTime;
                    doorPivot.localRotation = Quaternion.Slerp(startRot, endRot, Mathf.Clamp01(t / 0.45f));
                    yield return null;
                }
            }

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
