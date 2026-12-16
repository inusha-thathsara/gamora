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
            SitOnRock();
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
            // a broken stump is left behind - shrunk toward the rock it grows out of, so it never hangs in the air
            var root = RootPoint();
            transform.localScale = _baseScale * 0.4f;
            transform.position = root + (transform.position - root) * 0.4f;
            _basePos = transform.localPosition;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.material.color = new Color(0.25f, 0.3f, 0.35f);
            if (glow) glow.enabled = false;
            int have = inv != null ? inv.GetCount("crystal_shard") : 1;
            MadushaScreenFX.I.Message($"You broke off a glowing crystal shard!  ({have} in your bag)", 2.5f);
            if (door != null) door.CrystalLit(this);
        }

        /// <summary>Continue: this one was already broken off before (no shard given again).</summary>
        public void RestoreBroken()
        {
            if (IsLit) return;
            IsLit = true;
            var root = RootPoint();
            transform.localScale = _baseScale * 0.4f;
            transform.position = root + (transform.position - root) * 0.4f;
            _basePos = transform.localPosition;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.material.color = new Color(0.25f, 0.3f, 0.35f);
            if (glow) glow.enabled = false;
            if (door != null) door.CrystalLit(this);
        }

        /// <summary>A crystal that touches nothing (placed a little high in the scene) drops onto the rock below it.</summary>
        void SitOnRock()
        {
            var b = new Bounds(transform.position, Vector3.zero); bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) return;
            // not a floor: ourselves, triggers, anything physics-driven, and the cave traps (the rock trap hangs above the path)
            bool Mine(Collider c)
            {
                if (c.transform.IsChildOf(transform) || c.gameObject.layer == 2 || c.isTrigger || c.attachedRigidbody != null) return true;
                for (var t = c.transform; t != null; t = t.parent) if (t.name == "Traps" || t.name == "PuzzleCrystals" || t.GetComponent<PuzzleCrystal>() != null) return true;
                return false;
            }
            // how far is the floor under its base? (several rays across the base, the closest one counts)
            float gap = float.MaxValue; float floorY = 0f;
            var ex = b.extents * 0.7f;
            Vector3[] offs = { Vector3.zero, new Vector3(ex.x, 0f, 0f), new Vector3(-ex.x, 0f, 0f), new Vector3(0f, 0f, ex.z), new Vector3(0f, 0f, -ex.z) };
            foreach (var o in offs)
                foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 0.3f, b.center.z) + o, Vector3.down, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (Mine(h.collider)) continue;
                    float g = b.min.y - h.point.y;
                    if (g > -0.25f && g < gap) { gap = g; floorY = h.point.y; }
                }
            if (gap == float.MaxValue || gap < 0.04f) return;                       // already standing on the rock
            var delta = Vector3.down * (gap + b.size.y * 0.1f);                     // set it down, sunk in a little
            transform.position += delta;
            if (glow != null && !glow.transform.IsChildOf(transform)) glow.transform.position += delta;
        }

        /// <summary>Where the crystal meets the rock: the closest surface around it (floor, wall or ceiling) that isn't the crystal.</summary>
        Vector3 RootPoint()
        {
            var b = new Bounds(transform.position, Vector3.zero); bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            var c = b.center; float reach = b.extents.magnitude + 1.5f;
            Vector3 best = new Vector3(c.x, b.min.y, c.z); float bestD = float.MaxValue;
            Vector3[] dirs = { Vector3.down, -transform.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.up };
            foreach (var d in dirs)
                foreach (var h in Physics.RaycastAll(c, d, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(transform) || h.collider.gameObject.layer == 2) continue;
                    if (h.distance < bestD) { bestD = h.distance; best = h.point; }
                }
            return best;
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
                var rb = g.AddComponent<Rigidbody>(); rb.mass = 0.05f; rb.useGravity = true; rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearVelocity = (Random.insideUnitSphere + Vector3.up) * speed * 0.5f;
                Destroy(g, Random.Range(1.5f, 3f));
            }
        }
    }
}
