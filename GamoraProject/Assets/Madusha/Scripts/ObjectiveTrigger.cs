using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>Tells JungleObjectives when the player walks into this trigger (e.g. "cave", "door").</summary>
    public class ObjectiveTrigger : MonoBehaviour
    {
        public string id = "cave";
        bool _done;
        void OnTriggerEnter(Collider other)
        {
            if (_done || other.GetComponentInParent<PlayerStats>() == null) return;
            _done = true;
            JungleObjectives.I?.OnReached(id);
        }
    }
}
