using UnityEngine;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// [E] Pick up an item in the jungle (food, cloth...). Respects the bag limit of MadushaInventoryUI.
    /// A small firefly-like glint floats over it so it can be found in the dark (no real light = cheap).
    /// </summary>
    public class MadushaPickup : MonoBehaviour, IInteractable
    {
        public string itemId = "apple";
        public string displayName = "Apple";
        public int count = 1;
        public Material glintMaterial;

        bool _taken; Transform _glint; Vector3 _glintBase; float _phase;
        public string PromptText => _taken ? string.Empty : $"Pick up {displayName}";

        void Start()
        {
            if (GetComponentInChildren<Collider>() == null)
            {
                var b = gameObject.AddComponent<BoxCollider>(); b.center = Vector3.up * 0.2f; b.size = new Vector3(0.6f, 0.5f, 0.6f);
            }
            float top = transform.position.y + 0.35f;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // tiny things: no shadows (faster)
                top = Mathf.Max(top, r.bounds.max.y + 0.12f);
            }
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(g.GetComponent<Collider>());
            g.name = "Glint";
            g.transform.SetParent(transform, true);
            g.transform.position = new Vector3(transform.position.x, top, transform.position.z);
            g.transform.localScale = Vector3.one * 0.05f;
            var mr = g.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            if (glintMaterial != null) mr.sharedMaterial = glintMaterial;
            _glint = g.transform; _glintBase = g.transform.position; _phase = Random.Range(0f, 10f);
        }

        void Update()
        {
            if (_glint == null) return;
            float t = Time.time + _phase;
            _glint.position = _glintBase + new Vector3(Mathf.Sin(t * 0.9f) * 0.08f, Mathf.Sin(t * 1.7f) * 0.06f, Mathf.Cos(t * 0.7f) * 0.08f);
            _glint.localScale = Vector3.one * (0.035f + 0.025f * (0.5f + 0.5f * Mathf.Sin(t * 3.1f)));
        }

        public void Interact(GameObject interactor)
        {
            if (_taken || MadushaScreenFX.I.NoteBlocksInteract) return;
            var inv = interactor != null ? interactor.GetComponent<Gamora.Inventory.Inventory>() : null;
            if (inv == null) inv = FindAnyObjectByType<Gamora.Inventory.Inventory>();
            if (inv != null && !MadushaInventoryUI.HasRoom(inv, itemId, count))
            {
                int cap = MadushaInventoryUI.Capacity;
                MadushaScreenFX.I.Message($"Your bag is full ({cap}/{cap}).  Press [Tab] to eat or drop something.", 2.5f);
                JungleAmbience.I?.PlayStoneClick();
                return;
            }
            _taken = true;
            if (inv != null) inv.Add(itemId, count);
            JungleObjectives.I?.OnItemPicked(itemId);
            JungleAmbience.I?.PlayPickup();
            MadushaScreenFX.I.Message($"+{count} {displayName}", 1.1f);
            Destroy(gameObject);
        }
    }
}
