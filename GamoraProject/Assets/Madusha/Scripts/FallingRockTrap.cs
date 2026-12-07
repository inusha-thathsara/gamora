using System.Collections;
using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Walk into the trigger -> ceiling rumbles -> boulder drops.
    /// Put this on an empty object with a Box Collider (Is Trigger ON) covering the floor area under the rock.
    /// Drag the FallingBoulder (placed up near the ceiling, under the LooseCeilingRocks) into "Boulder".
    /// One-shot: after it falls, the boulder stays on the floor as an obstacle.
    /// </summary>
    public class FallingRockTrap : MonoBehaviour
    {
        public Transform boulder;
        public float warningTime = 0.7f;
        public float damage = 30f;
        public float hitRadius = 1.3f;
        public Light warningLight;        // optional: flickers during the rumble
        public AudioClip rumbleSound, crashSound;

        bool _fired;

        void Start()
        {
            if (rumbleSound == null) rumbleSound = Core.AudioLibrary.Load("Jungle/sfx_stone_door_rumble");
            if (crashSound == null) crashSound = Core.AudioLibrary.Load("Jungle/sfx_boulder_crash");
            if (boulder == null) return;
            var rb = boulder.GetComponent<Rigidbody>();
            if (rb == null) rb = boulder.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.mass = 400f;
            if (boulder.GetComponentInChildren<Collider>() == null)
            {
                var mf = boulder.GetComponentInChildren<MeshFilter>();
                if (mf != null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;
                }
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (_fired || boulder == null || other.GetComponentInParent<PlayerStats>() == null) return;
            _fired = true;
            StartCoroutine(Drop());
        }

        IEnumerator Drop()
        {
            if (rumbleSound) AudioSource.PlayClipAtPoint(rumbleSound, boulder.position);
            MadushaScreenFX.I.Message("The ceiling is cracking...", 1.2f);
            Vector3 start = boulder.position;
            for (float t = 0; t < warningTime; t += Time.deltaTime)   // shake
            {
                boulder.position = start + Random.insideUnitSphere * 0.04f;
                if (warningLight) warningLight.intensity = Random.Range(0.3f, 1.5f);
                yield return null;
            }
            boulder.position = start;
            var rb = boulder.GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.AddTorque(Random.insideUnitSphere * 200f, ForceMode.Impulse);

            bool hit = false;
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                if (!hit)
                {
                    foreach (var c in Physics.OverlapSphere(boulder.position, hitRadius))
                    {
                        var stats = c.GetComponentInParent<PlayerStats>();
                        if (stats != null && rb.linearVelocity.y < -2f)
                        {
                            stats.TakeDamage(damage); MadushaScreenFX.I.HurtFlash(); hit = true;
                            if (crashSound) AudioSource.PlayClipAtPoint(crashSound, boulder.position);
                            break;
                        }
                    }
                }
                yield return null;
            }
        }
    }
}
