using System.Collections;
using UnityEngine;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Sits a few metres in front of a scene exit (the team's gates). When the player walks in AND is allowed to leave,
    /// control is taken for a moment: the player keeps walking towards the exit while the screen fades to black,
    /// and the gate itself then loads the next scene. If nothing loads (requirement not met after all), control comes back.
    /// Placed by the World Dressing builder - the gates themselves are not changed.
    /// </summary>
    public class ExitWalk : MonoBehaviour
    {
        public enum Need { Nothing, Item, FuelAndCable, TowerActivated }
        public Need need = Need.Nothing;
        public string itemId = "torch";
        public Vector3 gatePoint;
        public float walkSpeed = 2.4f;
        public string leavingText = "";

        bool _busy;

        void OnTriggerEnter(Collider other)
        {
            if (_busy) return;
            var fpc = other.GetComponentInParent<FirstPersonController>();
            if (fpc == null || !fpc.enabled) return;
            var inv = other.GetComponentInParent<Inventory.Inventory>();
            if (!Allowed(inv)) return;
            StartCoroutine(Walk(fpc));
        }

        bool Allowed(Inventory.Inventory inv)
        {
            switch (need)
            {
                case Need.Item:
                    if (itemId == "torch" && QuestState.HasTorch) return true;
                    if (itemId == "fuse" && QuestState.HasFuse) return true;
                    return inv != null && inv.Has(itemId);
                case Need.FuelAndCable:
                    return !QuestState.TowerActivated
                        && (QuestState.HasFuel || (inv != null && inv.Has("fuel")))
                        && (QuestState.HasPowerCable || (inv != null && inv.Has("power_cable")));
                case Need.TowerActivated:
                    return QuestState.TowerActivated;
                default: return true;
            }
        }

        IEnumerator Walk(FirstPersonController fpc)
        {
            _busy = true;
            var fx = MadushaScreenFX.I;
            var cc = fpc.GetComponent<CharacterController>();
            fpc.enabled = false;
            string key = "leave_" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (StoryLines.Has(key)) { var l = StoryLines.Get(key); MadushaVoice.I.SayNow(key, l.speaker, l.text); }    // keeps playing into the next scene
            else if (!string.IsNullOrEmpty(leavingText)) fx.Message(leavingText, 2f);
            StartCoroutine(fx.FadeTo(1f, 2.2f));
            fx.Letterbox(true, 0.8f);
            var cam = Camera.main != null && Camera.main.transform.IsChildOf(fpc.transform) ? Camera.main.transform : null;
            Vector3 camPos = cam != null ? cam.localPosition : Vector3.zero;
            float vy = 0f, step = 0.1f;
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                if (cc == null) break;
                var to = gatePoint - fpc.transform.position; to.y = 0f;
                var dir = to.sqrMagnitude > 0.04f ? to.normalized : fpc.transform.forward;
                fpc.transform.rotation = Quaternion.Slerp(fpc.transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Time.deltaTime * 3f);
                vy = cc.isGrounded ? -1f : vy - 9.81f * Time.deltaTime;
                cc.Move((dir * walkSpeed + Vector3.up * vy) * Time.deltaTime);
                if (cam != null) cam.localPosition = camPos + Vector3.up * (Mathf.Abs(Mathf.Sin(t * 6.5f)) * 0.045f - 0.02f);
                step -= Time.deltaTime;
                if (step <= 0f) { step = 0.46f; AudioLibrary.Play2D("Footsteps/step_dirt_leaves_01", 0.3f, 0.9f, 1.1f); }
                yield return null;                                  // the gate trigger loads the next scene when we reach it
            }
            // still here: the gate didn't let us through
            if (cam != null) cam.localPosition = camPos;
            fx.Letterbox(false, 0.6f);
            yield return fx.FadeTo(0f, 0.8f);
            fpc.enabled = true;
            yield return new WaitForSeconds(2f);
            _busy = false;
        }
    }
}
