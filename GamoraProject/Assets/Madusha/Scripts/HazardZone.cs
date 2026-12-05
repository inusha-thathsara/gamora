using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Damage over time while the player stands inside (poison gas vent, toxic pond, hazard plants).
    /// Put on an object with a trigger collider (Box/Sphere Collider, Is Trigger ON).
    /// Optional: drag a Light in to make it pulse.
    /// </summary>
    public class HazardZone : MonoBehaviour
    {
        public float damagePerSecond = 8f;
        public string warningMessage = "Toxic gas! Get out!";
        public Light pulseLight;
        public float pulseSpeed = 2f;

        PlayerStats _inside; float _baseIntensity; float _flashTimer;

        void Start() { if (pulseLight) _baseIntensity = pulseLight.intensity; }

        void OnTriggerEnter(Collider other)
        {
            var s = other.GetComponentInParent<PlayerStats>();
            if (s == null) return;
            _inside = s;
            if (!string.IsNullOrEmpty(warningMessage)) MadushaScreenFX.I.Message(warningMessage, 1.5f);
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<PlayerStats>() == _inside) _inside = null;
        }

        void Update()
        {
            if (pulseLight) pulseLight.intensity = _baseIntensity * (0.6f + 0.4f * Mathf.Sin(Time.time * pulseSpeed));
            if (_inside == null || _inside.IsDead) return;
            var col = GetComponent<Collider>();
            if (col != null && !col.bounds.Contains(_inside.transform.position)) { _inside = null; return; }   // e.g. respawned elsewhere
            _inside.TakeDamage(damagePerSecond * Time.deltaTime);
            _flashTimer -= Time.deltaTime;
            if (_flashTimer <= 0f) { MadushaScreenFX.I.HurtFlash(); _flashTimer = 1.2f; }
        }
    }
}
