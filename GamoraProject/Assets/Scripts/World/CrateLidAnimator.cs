using System.Collections;
using UnityEngine;

namespace Gamora.World
{
    /// <summary>
    /// Animates a crate lid (or plays an open bounce) when LootContainer.onFirstOpened fires.
    /// </summary>
    public class CrateLidAnimator : MonoBehaviour
    {
        [SerializeField] Transform lidTransform;
        [SerializeField] Vector3 openRotationEuler = new(-75f, 0f, 0f);
        [SerializeField] float duration = 0.45f;
        [SerializeField] AudioSource openAudio;

        bool _played;

        public void PlayOpen()
        {
            if (_played) return;
            _played = true;
            if (openAudio != null) openAudio.Play();
            StartCoroutine(AnimateRoutine());
        }

        IEnumerator AnimateRoutine()
        {
            Transform target = lidTransform != null ? lidTransform : transform;
            Quaternion start = target.localRotation;
            Quaternion end = lidTransform != null
                ? start * Quaternion.Euler(openRotationEuler)
                : start * Quaternion.Euler(0f, 8f, 0f);

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                target.localRotation = Quaternion.Slerp(start, end, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            target.localRotation = end;
        }
    }
}
