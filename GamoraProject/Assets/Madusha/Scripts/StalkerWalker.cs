using System.Collections;
using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// "The Walker": a tall shadow that now and then appears behind the player in the dark jungle,
    /// sprints at them with footsteps, and vanishes the moment the player turns to look at it
    /// (or when it reaches them: a scare + small hit). Not in the cave. Mostly at dusk / night.
    /// </summary>
    public class StalkerWalker : MonoBehaviour
    {
        public Transform model;
        public float speed = 7.5f;
        public float minWait = 30f, maxWait = 60f;
        public float touchDamage = 6f;
        [Tooltip("Only hunt when the jungle is at least this dark (JungleDusk.Night). 0 = any time.")]
        [Range(0f, 1f)] public float minNight = 0.2f;

        Transform _player; PlayerStats _stats; JungleDusk _dusk; Terrain _terrain;
        bool _active;

        void Start()
        {
            _stats = FindFirstObjectByType<PlayerStats>(); if (_stats) _player = _stats.transform;
            _dusk = FindFirstObjectByType<JungleDusk>(); _terrain = Terrain.activeTerrain;
            if (model == null && transform.childCount > 0) model = transform.GetChild(0);
            SetVisible(false);
            StartCoroutine(Loop());
        }

        IEnumerator Loop()
        {
            yield return new WaitForSeconds(Random.Range(20f, 35f));
            while (true)
            {
                if (CanHunt()) yield return Hunt();
                yield return new WaitForSeconds(Random.Range(minWait, maxWait));
            }
        }

        bool CanHunt()
        {
            if (_player == null || _stats.IsDead) return false;
            if (_dusk != null && _dusk.Night < minNight) return false;
            // not under the cave ceiling
            if (Physics.Raycast(_player.position + Vector3.up * 0.5f, Vector3.up, 12f)) return false;
            return true;
        }

        IEnumerator Hunt()
        {
            var cam = Camera.main ? Camera.main.transform : _player;
            // appear behind the player
            var back = -cam.forward; back.y = 0; back.Normalize();
            var pos = _player.position + Quaternion.Euler(0, Random.Range(-35f, 35f), 0) * back * Random.Range(14f, 19f);
            pos.y = Ground(pos);
            transform.position = pos; Face();
            SetVisible(true); _active = true;
            JungleAmbience.I?.PlayWhisperAt(pos);
            float running = 0f, stepTimer = 0f;
            while (_active)
            {
                running += Time.deltaTime;
                var to = _player.position - transform.position; to.y = 0;
                float dist = to.magnitude;
                transform.position += to.normalized * speed * Time.deltaTime;
                var p = transform.position; p.y = Ground(p) + Mathf.Abs(Mathf.Sin(running * 9f)) * 0.08f; transform.position = p;
                Face();
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f) { JungleAmbience.I?.PlayFootstepAt(transform.position); stepTimer = 0.28f; }

                var toMe = transform.position + Vector3.up * 1.6f - cam.position;
                bool seen = running > 0.8f && Vector3.Angle(cam.forward, toMe) < 22f && dist < 25f;
                if (dist < 1.6f)
                {
                    _stats.TakeDamage(touchDamage);
                    MadushaScreenFX.I.HurtFlash();
                    yield return Vanish();
                }
                else if (seen) yield return Vanish();
                else if (running > 12f) yield return Vanish();
                yield return null;
            }
        }

        IEnumerator Vanish()
        {
            JungleAmbience.I?.PlayWhisperAt(transform.position);
            // quick flicker out
            for (int i = 0; i < 3; i++) { SetVisible(false); yield return new WaitForSeconds(0.05f); SetVisible(true); yield return new WaitForSeconds(0.04f); }
            SetVisible(false); _active = false;
        }

        float Ground(Vector3 p) => _terrain ? _terrain.SampleHeight(p) + _terrain.transform.position.y : p.y;
        void Face() { if (_player == null) return; var d = _player.position - transform.position; d.y = 0; if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d); }
        void SetVisible(bool on) { if (model) model.gameObject.SetActive(on); }
    }
}
