using System.Collections;
using UnityEngine;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// One spinning stone dial of the SymbolLock. [E] turns it one face (60 degrees).
    /// The symbol showing is worked out from which "Sym_..." child faces the player side of the lock.
    /// </summary>
    public class SymbolDial : MonoBehaviour, IInteractable
    {
        public SymbolLock owner;
        bool _turning;
        Renderer[] _glyphs;

        public string PromptText => owner == null || owner.Solved ? "" : !owner.Powered ? owner.UnpoweredPrompt : "Turn the dial";

        void Awake()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("Sym_")) list.Add(r);
            _glyphs = list.ToArray();
        }

        public void Interact(GameObject interactor)
        {
            if (_turning || owner == null || owner.Solved) return;
            if (!owner.Powered) { owner.TryInsertShards(interactor); return; }
            StartCoroutine(Turn());
        }

        IEnumerator Turn()
        {
            _turning = true;
            JungleAmbience.I?.PlayStoneClick();
            var start = transform.localRotation; var end = start * Quaternion.AngleAxis(60f, Vector3.up);
            for (float t = 0; t < 0.35f; t += Time.deltaTime) { transform.localRotation = Quaternion.Slerp(start, end, t / 0.35f); yield return null; }
            transform.localRotation = end;
            _turning = false;
            owner.DialChanged();
        }

        /// <summary>Name of the symbol facing the player, e.g. "Eye".</summary>
        public string Current
        {
            get
            {
                Vector3 front = owner != null ? owner.transform.forward : transform.forward;
                string best = ""; float bestDot = -9f;
                foreach (Transform c in GetComponentsInChildren<Transform>())
                {
                    if (!c.name.StartsWith("Sym_")) continue;
                    float d = Vector3.Dot((c.position - transform.position).normalized, front);
                    if (d > bestDot) { bestDot = d; best = c.name.Substring(4); }
                }
                return best;
            }
        }

        public void SetGlow(float strength)
        {
            if (_glyphs == null) return;
            foreach (var r in _glyphs)
            {
                var m = r.material;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.2f, 0.9f, 1f) * strength);
            }
        }
    }
}
