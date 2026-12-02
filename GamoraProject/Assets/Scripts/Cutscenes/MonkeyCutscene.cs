using System.Collections;
using UnityEngine;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Cutscenes
{
    /// <summary>
    /// Plays the beach crate monkey jump-out cutscene using the sculpted LowPolyMonkey model.
    /// </summary>
    public class MonkeyCutscene : MonoBehaviour
    {
        [SerializeField] GameObject monkeyObject;
        [SerializeField] Transform spawnPoint;
        [SerializeField] Transform fleeTarget;
        [SerializeField] float jumpDuration = 0.65f;
        [SerializeField] float fleeDuration = 2.2f;

        bool _played;

        public bool HasPlayed => _played;

        public void PlayCutscene()
        {
            if (_played) return;
            _played = true;
            StartCoroutine(CutsceneRoutine());
        }

        IEnumerator CutsceneRoutine()
        {
            var player = FindAnyObjectByType<FirstPersonController>();
            if (player != null) player.enabled = false;

            if (monkeyObject == null)
            {
                if (player != null) player.enabled = true;
                yield break;
            }

            Vector3 startPos = spawnPoint != null ? spawnPoint.position : transform.position + Vector3.up * 0.4f;
            Vector3 fleePos = fleeTarget != null ? fleeTarget.position : startPos + transform.forward * 16f;
            Vector3 dir = (fleePos - startPos);
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
            Vector3 landPos = startPos + dir * 2.6f;
            landPos.y = startPos.y - 0.35f;

            monkeyObject.SetActive(true);
            monkeyObject.transform.position = startPos;
            BeachAudioSynth.Instance?.PlayMonkeyScreech();

            // Arc out of the crate
            float t = 0f;
            while (t < jumpDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / jumpDuration);
                Vector3 pos = Vector3.Lerp(startPos, landPos, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 1.45f;
                monkeyObject.transform.position = pos;
                monkeyObject.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(Mathf.Lerp(-28f, 18f, u), 0f, 0f);
                yield return null;
            }

            if (player != null) player.enabled = true;

            // Bound rapidly into the jungle palms
            t = 0f;
            while (t < fleeDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / fleeDuration);
                Vector3 pos = Vector3.Lerp(landPos, fleePos, u);
                float hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 7f));
                pos.y += hop * 0.32f;
                monkeyObject.transform.position = pos;
                monkeyObject.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(Mathf.Sin(u * Mathf.PI * 14f) * 10f, 0f, 0f);
                yield return null;
            }

            monkeyObject.SetActive(false);
        }
    }
}
