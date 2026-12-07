using System.Collections;
using UnityEngine;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// [E] Rest at the bedroll: screen fades out, health + stamina restored.
    /// Put on the RestBedroll (it needs a collider so the player's [E] ray can hit it).
    /// </summary>
    public class RestSpot : MonoBehaviour, IInteractable
    {
        public float healAmount = 60f;
        public float cooldown = 30f;
        [TextArea] public string wakeMessage = "You feel rested.";

        float _nextUse;
        public string PromptText => Time.time < _nextUse ? "Too restless to sleep again yet" : "Rest";

        void Start()
        {
            var fireClip = Core.AudioLibrary.Load("Ambient/amb_campfire_crackle");
            if (fireClip != null)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.clip = fireClip;
                src.loop = true;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 2f;
                src.maxDistance = 22f;
                src.volume = 0.55f;
                src.Play();
            }
        }

        public void Interact(GameObject interactor)
        {
            if (Time.time < _nextUse) return;
            var stats = interactor.GetComponentInParent<PlayerStats>();
            if (stats == null || stats.IsDead) return;
            _nextUse = Time.time + cooldown;
            DeathRespawn.I?.SetCheckpointHere();
            StartCoroutine(Rest(stats, interactor));
        }

        IEnumerator Rest(PlayerStats stats, GameObject player)
        {
            var move = player.GetComponent<FirstPersonController>();
            if (move) move.enabled = false;
            yield return MadushaScreenFX.I.FadeTo(1f, 1.2f);
            stats.Heal(healAmount);
            stats.RestoreStamina(999f);
            yield return new WaitForSeconds(1.5f);
            yield return MadushaScreenFX.I.FadeTo(0f, 1.2f);
            if (move) move.enabled = true;
            MadushaScreenFX.I.Message(wakeMessage);
        }
    }
}
