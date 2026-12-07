using System.Collections;
using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Pressure plate -> spikes shoot up -> damage anyone standing on the spikes.
    /// Put this on the PressurePlate (needs a trigger collider: Box Collider, Is Trigger ON, a bit taller than the plate).
    /// Drag the SpikeTrap_Spikes object into "Spikes". Place the spikes a little in front of the plate,
    /// or right under it for a nasty surprise.
    /// </summary>
    public class SpikeTrap : MonoBehaviour
    {
        public Transform spikes;
        [Tooltip("How far the spikes are hidden below the floor before they shoot up.")]
        public float hiddenDepth = 1.0f;
        public float warningDelay = 0.4f;
        public float upTime = 1.5f;
        public float rearmTime = 2.5f;
        public float damage = 35f;
        [Tooltip("Size of the damage area around the spikes (metres).")]
        public Vector3 damageArea = new Vector3(2f, 1.2f, 2f);
        public AudioClip clickSound, spikeSound;

        Vector3 _upPos, _downPos;
        Transform _plate;
        Vector3 _plateUp;
        bool _busy;

        void Start()
        {
            if (clickSound == null) clickSound = Core.AudioLibrary.Load("Jungle/sfx_stone_dial_click");
            if (spikeSound == null) spikeSound = Core.AudioLibrary.Load("Jungle/sfx_spike_trap_clang");
            _plate = transform; _plateUp = _plate.localPosition;
            if (spikes != null)
            {
                _upPos = spikes.localPosition;
                _downPos = _upPos + (spikes.parent != null ? spikes.parent.InverseTransformVector(Vector3.down * hiddenDepth) : Vector3.down * hiddenDepth);
                spikes.localPosition = _downPos;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (_busy || other.GetComponentInParent<PlayerStats>() == null) return;
            StartCoroutine(Fire());
        }

        IEnumerator Fire()
        {
            _busy = true;
            _plate.localPosition = _plateUp + Vector3.down * 0.05f;
            if (clickSound) AudioSource.PlayClipAtPoint(clickSound, transform.position);
            yield return new WaitForSeconds(warningDelay);

            if (spikes != null)
            {
                if (spikeSound) AudioSource.PlayClipAtPoint(spikeSound, spikes.position);
                for (float t = 0; t < 0.08f; t += Time.deltaTime) { spikes.localPosition = Vector3.Lerp(_downPos, _upPos, t / 0.08f); yield return null; }
                spikes.localPosition = _upPos;
                foreach (var c in Physics.OverlapBox(spikes.position + Vector3.up * damageArea.y * 0.5f, damageArea * 0.5f, spikes.rotation))
                {
                    var stats = c.GetComponentInParent<PlayerStats>();
                    if (stats != null) { stats.TakeDamage(damage); MadushaScreenFX.I.HurtFlash(); MadushaScreenFX.I.Message("Spikes! Watch the floor..."); break; }
                }
                yield return new WaitForSeconds(upTime);
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { spikes.localPosition = Vector3.Lerp(_upPos, _downPos, t / 0.6f); yield return null; }
                spikes.localPosition = _downPos;
            }
            _plate.localPosition = _plateUp;
            yield return new WaitForSeconds(rearmTime);
            _busy = false;
        }

        void OnDrawGizmosSelected()
        {
            if (spikes == null) return;
            Gizmos.color = new Color(1, 0, 0, 0.35f);
            Gizmos.matrix = Matrix4x4.TRS(spikes.position + Vector3.up * damageArea.y * 0.5f, spikes.rotation, Vector3.one);
            Gizmos.DrawCube(Vector3.zero, damageArea);
        }
    }
}
