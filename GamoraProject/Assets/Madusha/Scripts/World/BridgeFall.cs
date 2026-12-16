using System.Collections;
using TMPro;
using UnityEngine;
using Gamora.Player;
using Gamora.Core;

namespace Gamora.Madusha
{
    /// <summary>
    /// Army Camp rope bridge: slip off it and you get a death cutscene instead of the instant game-over.
    /// Slow-motion, the camera tips up to watch the bridge shrink away above you, a scream, the rush of the drop,
    /// impact, "YOU FELL"; then you're back at the start of the bridge and he says he has to cross it slowly.
    /// It catches the fall before the team's out-of-bounds check (which only runs while the controller is enabled).
    /// Runtime only - the scene and the team's scripts are untouched.
    /// </summary>
    public class BridgeFall : MonoBehaviour
    {
        FirstPersonController _fpc; CharacterController _cc; PlayerStats _stats;
        Bounds _deck; bool _ok, _busy; Vector3 _start, _spawn; Quaternion _startRot;
        float _lastGroundedOnDeck = -99f;

        IEnumerator Start()
        {
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _stats = FindAnyObjectByType<PlayerStats>();
            if (_fpc == null) yield break;
            _cc = _fpc.GetComponent<CharacterController>();
            _spawn = _fpc.transform.position;
            for (int i = 0; i < 10 && !BridgeGap.Ready; i++) yield return null;     // the broken bridge rebuilds itself first
            float best = 0f;
            if (BridgeGap.Ready) { _deck = BridgeGap.Deck; _ok = true; best = float.MaxValue; }
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (best == float.MaxValue || t.name != "WalkableBridgeDeck") continue;
                var col = t.GetComponent<Collider>(); if (col == null) continue;
                var b = col.bounds; float len = Mathf.Max(b.size.x, b.size.z);
                if (len > best) { best = len; _deck = b; _ok = true; }
            }
            if (!_ok) yield break;
            // the end of the bridge nearest where you came in from is "the start"
            bool alongZ = _deck.size.z >= _deck.size.x;
            var axis = alongZ ? Vector3.forward : Vector3.right;
            float half = (alongZ ? _deck.extents.z : _deck.extents.x) + 1.6f;
            var endA = _deck.center + axis * half; var endB = _deck.center - axis * half;
            var end = (endA - _spawn).sqrMagnitude < (endB - _spawn).sqrMagnitude ? endA : endB;
            if (StoryFX.Ground(end + Vector3.up * 3f, out var g, out _, 10f)) end = g;
            _start = end + Vector3.up * 1.1f;
            var into = _deck.center - end; into.y = 0f;
            _startRot = Quaternion.LookRotation(into.sqrMagnitude > 0.01f ? into.normalized : axis);
        }

        void Update()
        {
            if (!_ok || _busy || _fpc == null || !_fpc.enabled || _stats == null || _stats.IsDead) return;
            var p = _fpc.transform.position;
            var wide = _deck; wide.Expand(new Vector3(14f, 0f, 14f));
            bool overGorge = p.x > wide.min.x && p.x < wide.max.x && p.z > wide.min.z && p.z < wide.max.z;
            bool onDeck = p.x > _deck.min.x - 0.6f && p.x < _deck.max.x + 0.6f && p.z > _deck.min.z - 0.6f && p.z < _deck.max.z + 0.6f && p.y > _deck.max.y - 0.2f;
            if (onDeck) _lastGroundedOnDeck = Time.time;
            if (!onDeck && p.y > _deck.max.y - 0.2f) return;
            // below the deck, near it, and was on (or right by) the bridge in the last few seconds
            if (overGorge && p.y < _deck.min.y - 1.3f && Time.time - _lastGroundedOnDeck < 6f)
                StartCoroutine(Fall());
        }

        IEnumerator Fall()
        {
            _busy = true;
            var fx = MadushaScreenFX.I;
            _fpc.enabled = false;
            if (_cc) _cc.enabled = false;
            var hidden = StoryFX.HideTeamCanvases();
            fx.Letterbox(true, 0.3f);
            var cam = Camera.main; var ct = cam != null ? cam.transform : _fpc.transform;
            var camRot0 = ct.localRotation;
            var scream = StoryFX.Sfx("fall_scream");
            if (scream != null) StoryFX.Play2D(scream, 1f);
            Time.timeScale = 0.35f;
            // 1) slow motion: tip back and look up at the bridge falling away
            float vy = -3f; var p = _fpc.transform.position;
            var look = new Vector3(Mathf.Clamp(p.x, _deck.min.x, _deck.max.x), _deck.max.y + 1f, Mathf.Clamp(p.z, _deck.min.z, _deck.max.z));
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
            {
                vy -= 9.8f * Time.deltaTime; p.y += vy * Time.deltaTime; _fpc.transform.position = p;
                var want = Quaternion.LookRotation(look - ct.position);
                ct.rotation = Quaternion.Slerp(ct.rotation, want * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 8f), Time.unscaledDeltaTime * 3f);
                yield return null;
            }
            // 2) real speed: the drop rushes in, the dark swallows you
            Time.timeScale = 1f;
            var fade = fx.FadeTo(1f, 0.9f, Color.black);
            StartCoroutine(fade);
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                vy -= 9.8f * Time.deltaTime; p.y += vy * Time.deltaTime; _fpc.transform.position = p;
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(look - ct.position), Time.deltaTime * 4f);
                ct.position += Random.insideUnitSphere * 0.04f * (t / 0.9f);
                yield return null;
            }
            AudioLibrary.Play2D("Jungle/sfx_boulder_crash", 1f, 0.5f, 0.55f);
            fx.HurtFlash();
            // 3) the card
            var canvas = MadushaUI.MakeCanvas(transform, "YouFell", 620);
            var title = MadushaUI.Text(canvas.transform, new Vector2(0f, 0.48f), new Vector2(1f, 0.62f), 86, new Color(0.75f, 0.08f, 0.06f), FontStyles.Bold);
            title.characterSpacing = 26f; title.text = "YOU FELL"; title.alpha = 0f;
            var sub = MadushaUI.Text(canvas.transform, new Vector2(0f, 0.41f), new Vector2(1f, 0.47f), 24, MadushaUI.Muted, FontStyles.Italic);
            sub.text = "The gorge doesn't give second chances... this time it did."; sub.alpha = 0f;
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { title.alpha = t / 1.2f; title.characterSpacing = 26f + t * 6f; yield return null; }
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { sub.alpha = t / 0.8f; yield return null; }
            yield return new WaitForSeconds(1.8f);
            for (float t = 0; t < 0.7f; t += Time.deltaTime) { title.alpha = sub.alpha = 1f - t / 0.7f; yield return null; }
            Destroy(canvas.gameObject);
            // 4) back at the start of the bridge
            ct.localRotation = camRot0;
            _fpc.transform.SetPositionAndRotation(_start, _startRot);
            if (_cc) _cc.enabled = true;
            _stats.RestoreStamina(999f);
            yield return new WaitForSeconds(0.4f);
            fx.Letterbox(false, 0.6f);
            yield return fx.FadeTo(0f, 1.2f, Color.black);
            StoryFX.Show(hidden);
            _fpc.enabled = true;
            StoryFX.Say("bridge_retry");
            _lastGroundedOnDeck = -99f;
            _busy = false;
        }

        void OnDisable() { if (_busy) Time.timeScale = 1f; }
    }
}
