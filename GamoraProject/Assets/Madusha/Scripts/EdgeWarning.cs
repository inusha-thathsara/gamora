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
            var player = other.GetComponentInParent<Gamora.Player.PlayerStats>();
            if (player == null) return;
            var terrain = Terrain.activeTerrain;
            Vector3 feet = player.transform.position;
            // The boundary triggers span underground tunnels as well as the surface.
            if (terrain != null && terrain.gameObject.scene == gameObject.scene &&
                feet.y < terrain.SampleHeight(feet) + terrain.transform.position.y - 1f)
                return;
            var ambience = JungleAmbience.I;
            if (ambience != null && Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.up,
                    out var roof, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                roof.collider.name == ambience.caveColliderName)
                return;
            if (Time.time - _last < 4f) return;
            _last = Time.time;
            MadushaScreenFX.I.Message(message, 2f);
        }
    }
}
