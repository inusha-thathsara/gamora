using UnityEngine;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// [E] Activate a dim crystal -> it lights up bright. When all crystals of a CrystalDoor are lit, the door opens.
    /// Needs a collider so the player's [E] ray can hit it.
    /// </summary>
    public class PuzzleCrystal : MonoBehaviour, IInteractable
    {
        public CrystalDoor door;
        public Light glow;
        public float dimIntensity = 0.35f, litIntensity = 3f;
        public Color dimColor = new Color(0.2f, 0.4f, 0.6f), litColor = new Color(0.3f, 1f, 0.95f);

        public bool IsLit { get; private set; }
        public string PromptText => IsLit ? "" : "Touch the crystal";

        void Start() { SetLook(false); }

        public void Interact(GameObject interactor)
        {
            if (IsLit) return;
            IsLit = true; SetLook(true);
            JungleAmbience.I?.PlayChime();
            if (door != null) door.CrystalLit(this);
        }

        void SetLook(bool lit)
        {
            if (glow) { glow.intensity = lit ? litIntensity : dimIntensity; glow.color = lit ? litColor : dimColor; glow.range = lit ? 7f : 3f; }
            foreach (var r in GetComponentsInChildren<Renderer>())
                r.material.color = lit ? Color.white : new Color(0.35f, 0.45f, 0.55f);
        }

        void Update()
        {
            if (!IsLit && glow) glow.intensity = dimIntensity * (0.7f + 0.3f * Mathf.Sin(Time.time * 2f + transform.position.x));
        }
    }
}
