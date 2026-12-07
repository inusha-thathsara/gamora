using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>Trigger near the edge of the map: tells the player they can't go further (the wall behind it blocks them).</summary>
    public class EdgeWarning : MonoBehaviour
    {
        public string message = "The jungle is too thick to go this way.";
        static float _last = -10f;

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<Gamora.Player.PlayerStats>() == null) return;
            if (Time.time - _last < 4f) return;
            _last = Time.time;
            MadushaScreenFX.I.Message(message, 2f);
        }
    }
}
