using System.Collections;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// A pair of glowing eyes watching from the dark. Blinks now and then. If the player gets close
    /// or stares straight at it, it vanishes and reappears later at another of its spots (sometimes with a growl).
    /// </summary>
    public class GlowingEyes : MonoBehaviour
    {
        public Transform player;
        public Transform[] eyes;
        public Light glow;
        public Vector3[] otherSpots;          // places it can teleport to
        public float vanishDistance = 9f;
        public float stareAngle = 6f;
        [Range(0f, 1f)] public float nightBoost = 0f;   // set by JungleDusk: eyes brighter at night

        bool _hidden; float _baseIntensity;

        void Start()
        {
            if (player == null) { var p = FindAnyObjectByType<Gamora.Player.PlayerStats>(); if (p) player = p.transform; }
            if (glow) _baseIntensity = glow.intensity;
            // the same soft glowing eyes as everywhere else: hide the plain eye mesh, add the glow on it
            if (eyes != null)
                foreach (var e in eyes)
                {
                    if (e == null) continue;
                    foreach (var r in e.GetComponents<Renderer>()) r.enabled = false;
                    StoryFX.EyeGlow(e, Vector3.zero, 0.36f);
                }
            StartCoroutine(Blink());
        }

        void Update()
        {
            if (glow) glow.intensity = _baseIntensity * (1f + nightBoost);
            if (_hidden || player == null) return;
            var cam = Camera.main ? Camera.main.transform : player;
            var to = transform.position - cam.position;
            bool close = to.magnitude < vanishDistance;
            bool stared = to.magnitude < 30f && Vector3.Angle(cam.forward, to) < stareAngle;
            if (close || stared) StartCoroutine(Vanish(stared && !close));
        }

        IEnumerator Blink()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(2f, 6f));
                if (_hidden) continue;
                Show(false); yield return new WaitForSeconds(0.12f);
                if (!_hidden) Show(true);
            }
        }

        IEnumerator Vanish(bool growl)
        {
            _hidden = true;
            yield return new WaitForSeconds(growl ? 0.35f : 0.05f);   // a moment of eye contact...
            Show(false);
            if (growl) JungleAmbience.I?.PlayGrowlAt(transform.position);
            yield return new WaitForSeconds(Random.Range(8f, 20f));
            if (otherSpots != null && otherSpots.Length > 0)
                transform.position = otherSpots[Random.Range(0, otherSpots.Length)];
            if (player != null)
            {
                var look = player.position - transform.position; look.y = 0;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            }
            Show(true); _hidden = false;
        }

        void Show(bool on)
        {
            if (eyes != null) foreach (var e in eyes) if (e) e.gameObject.SetActive(on);
            if (glow) glow.enabled = on;
        }
    }
}
