using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// First-person arrival when a scene starts:
    /// WalkIn - fade in from black while the player walks a few metres into the new area by themselves (head bob + footsteps),
    /// WakeUp - the player lies on the ground, blinks awake and gets up (used on the beach).
    /// A location title card is shown, then control goes back to the player.
    /// </summary>
    public class ArrivalIntro : MonoBehaviour
    {
        FirstPersonController _fpc; SceneLookProfile _p;

        public void Begin(FirstPersonController fpc, SceneLookProfile p)
        {
            _fpc = fpc; _p = p;
            var fx = MadushaScreenFX.I;
            fx.StartCoroutine(fx.FadeTo(1f, 0f));          // black from the very first frame
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return null;                                // let every Start() run first (inventory restore, spawn...)
            var fx = MadushaScreenFX.I;
            var cc = _fpc.GetComponent<CharacterController>();
            var cam = Camera.main != null && Camera.main.transform.IsChildOf(_fpc.transform) ? Camera.main.transform : _fpc.GetComponentInChildren<Camera>()?.transform;
            _fpc.enabled = false;
            Vector3 camPos = cam != null ? cam.localPosition : Vector3.zero;
            Quaternion camRot = cam != null ? cam.localRotation : Quaternion.identity;

            TitleCard.Show(_p.title, _p.subtitle, _p.arrival == ArrivalStyle.WakeUp ? 3.2f : 1.2f);
            fx.Letterbox(true, 0.01f);                                       // cinematic bars while we don't have control
            StartCoroutine(FocusPull(_p.arrival == ArrivalStyle.WakeUp ? 6f : 3.5f));

            if (_p.arrival == ArrivalStyle.WakeUp && cam != null)     // (Awaken on a second visit falls through to the walk-in)
            {
                // lying on the back, looking at the sky, head tilted
                var lyingPos = camPos + Vector3.down * 1.15f; var lyingRot = Quaternion.Euler(-70f, 0f, 70f);
                cam.localPosition = lyingPos; cam.localRotation = lyingRot;
                // blink awake
                float[] blinks = { 0.55f, 1f, 0.3f, 0.9f, 0f };
                foreach (var b in blinks) yield return fx.FadeTo(b, b > 0.6f ? 0.35f : 0.6f);
                yield return new WaitForSeconds(0.6f);
                fx.Message("...where am I?", 2f);
                yield return new WaitForSeconds(0.8f);
                // sit up, then stand up
                for (float t = 0; t < 3f; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / 3f);
                    float wobble = Mathf.Sin(t * 5f) * 0.03f * (1f - k);
                    cam.localPosition = Vector3.Lerp(lyingPos, camPos, k) + Vector3.right * wobble;
                    cam.localRotation = Quaternion.Slerp(lyingRot, camRot, k) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 4f * (1f - k));
                    yield return null;
                }
            }
            else if (cc != null)
            {
                // start a few metres back and walk in
                var t0 = _fpc.transform; var end = t0.position;
                var fwd = t0.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
                float dist = _p.walkDistance;
                var chest = end + Vector3.up * 1f;
                if (Physics.SphereCast(chest, 0.35f, -fwd, out var hit, dist, ~0, QueryTriggerInteraction.Ignore)) dist = Mathf.Max(0f, hit.distance - 0.6f);
                var start = end - fwd * dist;
                if (dist > 1f && Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out var g, 10f, ~0, QueryTriggerInteraction.Ignore))
                {
                    cc.enabled = false; t0.position = new Vector3(start.x, Mathf.Max(g.point.y + cc.height * 0.5f, start.y), start.z); cc.enabled = true;
                    StartCoroutine(fx.FadeTo(0f, 1.6f));
                    float secs = Mathf.Max(1.5f, _p.walkSeconds * dist / Mathf.Max(0.1f, _p.walkDistance));
                    float stepTimer = 0.2f; float vy = 0f;
                    for (float t = 0; t < secs; t += Time.deltaTime)
                    {
                        float k = t / secs;
                        float speed = dist / secs * (k < 0.15f ? k / 0.15f : k > 0.85f ? (1f - k) / 0.15f : 1f) * 1.18f;   // ease in/out
                        vy = cc.isGrounded ? -1f : vy - 9.81f * Time.deltaTime;
                        cc.Move((fwd * speed + Vector3.up * vy) * Time.deltaTime);
                        if (cam != null) cam.localPosition = camPos + Vector3.up * (Mathf.Abs(Mathf.Sin(t * 6.5f)) * 0.045f - 0.02f);
                        stepTimer -= Time.deltaTime;
                        if (stepTimer <= 0f) { stepTimer = 0.48f; if (!string.IsNullOrEmpty(_p.footstep)) AudioLibrary.Play2D(_p.footstep, 0.35f, 0.9f, 1.1f); }
                        yield return null;
                    }
                }
                else yield return fx.FadeTo(0f, 1.6f);
            }
            else yield return fx.FadeTo(0f, 1.6f);

            if (cam != null) { cam.localPosition = camPos; cam.localRotation = camRot; }
            fx.Letterbox(false, 1f);
            if (CinematicLook.I != null) CinematicLook.I.SetFocusBlur(0f);
            _fpc.enabled = true;
            yield return fx.FadeTo(0f, 0.3f);
            Destroy(this);
        }

    
        // background blurred at first, then pulls into focus (like a film camera)
        IEnumerator FocusPull(float seconds)
        {
            var look = CinematicLook.I;
            if (look == null) yield break;
            for (float t = 0; t < seconds; t += Time.deltaTime) { look.SetFocusBlur(1f - Mathf.SmoothStep(0f, 1f, t / seconds)); yield return null; }
            look.SetFocusBlur(0f);
        }
    }
}
