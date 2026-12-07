using System.Collections;
using UnityEngine;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// A small glowing crystal growing out of the cave wall. Hit it with [E] a few times to break off a
    /// glowing CRYSTAL SHARD (goes into your bag as a key item). The stone lock needs 3 shards to wake up.
    /// Needs a collider so the player's [E] ray can hit it.
    /// </summary>
    public class PuzzleCrystal : MonoBehaviour, IInteractable
    {
        public CrystalDoor door;
        public Light glow;
        public int hitsToBreak = 3;
        public float dimIntensity = 0.6f, litIntensity = 3f;
        public Color dimColor = new Color(0.25f, 0.75f, 1f), litColor = new Color(0.3f, 1f, 0.95f);

        /// <summary>True once the shard has been broken off and taken.</summary>
        public bool IsLit { get; private set; }
        public string PromptText => IsLit ? "" : _hits == 0 ? "Break off a crystal shard" : $"Hit it again ({_hits}/{hitsToBreak})";

        int _hits; bool _busy; Vector3 _basePos, _baseScale;

        void Start()
        {
            _basePos = transform.localPosition; _baseScale = transform.localScale;
            if (glow) { glow.color = dimColor; glow.range = 3.5f; }
        }

        void Update()
        {
            if (!IsLit && !_busy && glow) glow.intensity = dimIntensity * (0.7f + 0.3f * Mathf.Sin(Time.time * 2f + transform.position.x));
        }

        public void Interact(GameObject interactor)
        {
            if (IsLit || _busy) return;
            StartCoroutine(Hit(interactor));
        }

        IEnumerator Hit(GameObject who)
        {
            _busy = true; _hits++;
            JungleAmbience.I?.PlayCrystalCrackAt(transform.position);
            Debris(3, 2.5f);
            if (glow) { glow.color = litColor; glow.intensity = litIntensity; }
            for (float t = 0; t < 0.25f; t += Time.deltaTime)                 // shake
            {
                transform.localPosition = _basePos + Random.insideUnitSphere * 0.03f * (1f - t / 0.25f);
                yield return null;
            }
            transform.localPosition = _basePos;
            if (glow) { glow.color = dimColor; glow.intensity = dimIntensity; }
            if (_hits >= hitsToBreak) Break(who);
            else MadushaScreenFX.I.Message("*crack*  The crystal splinters...", 1.2f);
            _busy = false;
        }

        void Break(GameObject who)
        {
            IsLit = true;
            Debris(9, 4f);
            var inv = who != null ? who.GetComponent<Gamora.Inventory.Inventory>() : null;
            if (inv == null) inv = FindAnyObjectByType<Gamora.Inventory.Inventory>();
            if (inv != null) inv.Add("crystal_shard", 1);
            transform.localScale = _baseScale * 0.4f;                           // a broken stump is left behind
            foreach (var r in GetComponentsInChildren<Renderer>()) r.material.color = new Color(0.25f, 0.3f, 0.35f);
            if (glow) glow.enabled = false;
            int have = inv != null ? inv.GetCount("crystal_shard") : 1;
            MadushaScreenFX.I.Message($"You broke off a glowing crystal shard!  ({have} in your bag)", 2.5f);
            if (door != null) door.CrystalLit(this);
        }

        void Debris(int count, float speed)
        {
            var src = GetComponentInChildren<Renderer>();
            if (src == null) return;
            for (int i = 0; i < count; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.layer = 2;                                                    // Ignore Raycast: never blocks [E]
                g.transform.position = src.bounds.center + Random.insideUnitSphere * 0.15f;
                g.transform.rotation = Random.rotation;
                g.transform.localScale = new Vector3(0.03f, 0.09f, 0.03f) * Random.Range(0.6f, 1.3f);
                g.GetComponent<Renderer>().sharedMaterial = src.sharedMaterial;
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var rb = g.AddComponent<Rigidbody>(); rb.mass = 0.05f;
                rb.linearVelocity = (Random.insideUnitSphere + Vector3.up) * speed * 0.5f;
                Destroy(g, Random.Range(1.5f, 3f));
            }
        }
    }
}
