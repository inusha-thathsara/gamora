using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Gamora.Core;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// Army Camp: the team placed the fuel can and the power cable side by side. At runtime (the scene file is not touched)
    /// this moves them into two different tents on opposite sides of the camp, and dresses each spot so it makes sense:
    /// the fuel sits with the fuel drums, the cable next to a cable reel and a junction box.
    /// </summary>
    public class CampSearch : MonoBehaviour
    {
        public static Transform Fuel { get; private set; }
        public static Transform Cable { get; private set; }
        public static string FuelWhere = "", CableWhere = "";

        static readonly FieldInfo ItemField = typeof(PickupItem).GetField("itemId", BindingFlags.Instance | BindingFlags.NonPublic);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Fuel = null; Cable = null; }

        void Start()
        {
            Fuel = null; Cable = null;
            if (QuestState.TowerActivated) return;
            PickupItem fuel = null, cable = null;
            foreach (var p in FindObjectsByType<PickupItem>())
            {
                if (p.IsCollected) continue;
                var id = ItemField != null ? ItemField.GetValue(p) as string : null;
                if (id == "fuel") fuel = p; else if (id == "power_cable") cable = p;
            }
            var tents = new List<Transform>();
            var dress = GameObject.Find("MadushaDressing");
            var tr = dress != null ? dress.transform.Find("Tents") : null;
            if (tr != null) foreach (Transform t in tr) tents.Add(t);

            var spawn = FindAnyObjectByType<Gamora.Player.FirstPersonController>();
            Vector3 from = spawn != null ? spawn.transform.position : Vector3.zero;
            if (tents.Count >= 2 && fuel != null && cable != null)
            {
                // fuel: the tent furthest from where you walk in; cable: the tent furthest from the fuel tent
                tents.Sort((a, b) => (b.position - from).sqrMagnitude.CompareTo((a.position - from).sqrMagnitude));
                var fuelTent = tents[0];
                Transform cableTent = null; float best = -1f;
                foreach (var t in tents) { float d = (t.position - fuelTent.position).sqrMagnitude; if (t != fuelTent && d > best) { best = d; cableTent = t; } }
                Put(fuel.transform, fuelTent, true, from);
                Put(cable.transform, cableTent, false, from);
                FuelWhere = "by the far tent"; CableWhere = "by a tent across the camp";
            }
            else if (fuel != null && cable != null)
            {
                // no tents: at least split them up
                var off = cable.transform.position - fuel.transform.position; off.y = 0f;
                off = off.sqrMagnitude > 0.01f ? off.normalized : Vector3.right;
                var p = cable.transform.position + off * 18f;
                if (StoryFX.Ground(p, out var g, out _)) cable.transform.position = g + Vector3.up * 0.15f;
            }
            Fuel = fuel != null ? fuel.transform : null;
            Cable = cable != null ? cable.transform : null;
        }

        static Bounds TentBounds(Transform tent)
        {
            var b = new Bounds(tent.position, Vector3.one * 2f); bool any = false;
            foreach (var r in tent.GetComponentsInChildren<Renderer>())
            { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            foreach (var c in tent.GetComponentsInChildren<Collider>())
            { if (c.isTrigger) continue; if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
            return b;
        }

        // highest ground under p that isn't the tent itself
        static bool FloorAt(Vector3 p, Transform tent, float top, out Vector3 g)
        {
            g = p; float best = float.NegativeInfinity; bool ok = false;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, top - p.y + 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(tent)) continue;
                if (h.collider.GetComponentInParent<PickupItem>() != null) continue;
                if (h.normal.y < 0.8f) continue;
                if (h.point.y > best) { best = h.point.y; g = h.point; ok = true; }
            }
            return ok;
        }

        /// <summary>
        /// A spot on open ground right outside the tent, on the side facing where the player comes from,
        /// so the item can be seen and picked up without walking into the tent's collider.
        /// </summary>
        internal static Vector3 Outside(Transform tent, Vector3 toward, float sideBias, out Vector3 outDir)
        {
            var b = TentBounds(tent);
            var c = b.center; c.y = b.min.y;
            var dir = toward - c; dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : tent.forward;
            float r = Mathf.Max(b.extents.x, b.extents.z) + 0.9f;
            float top = b.max.y + 3f;
            Vector3 first = c + dir * r; outDir = dir; bool haveFirst = false;
            for (int k = 0; k <= 14; k++)
            {
                float ang = (k == 0 ? 0f : ((k + 1) / 2) * 25f * ((k % 2 == 1) ? 1f : -1f)) + sideBias;
                var d = Quaternion.Euler(0f, ang, 0f) * dir;
                for (float extra = 0f; extra <= 1.6f; extra += 0.8f)
                {
                    var p = c + d * (r + extra);
                    if (!FloorAt(p, tent, top, out var g)) continue;
                    if (!haveFirst) { first = g; outDir = d; haveFirst = true; }
                    bool blocked = Physics.CheckCapsule(g + Vector3.up * 0.45f, g + Vector3.up * 1.6f, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    if (!blocked) { outDir = d; return g; }
                }
            }
            return first;
        }

        static void Put(Transform item, Transform tent, bool isFuel, Vector3 from)
        {
            // just outside the tent, facing the open camp (the tents themselves can't be walked into)
            var spot = Outside(tent, from, isFuel ? -15f : 15f, out var outDir);
            var side = Vector3.Cross(Vector3.up, outDir).normalized;
            item.position = spot + Vector3.up * 0.15f;
            item.rotation = Quaternion.LookRotation(-outDir);
            foreach (var rb in item.GetComponentsInChildren<Rigidbody>()) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.position = item.position; }
            var rot = Quaternion.LookRotation(outDir);
            // dressing sits against the tent wall, to the sides, with no collision so it never blocks the pickup
            Vector3 Wall(float s, float back)
            {
                var q = spot + side * s - outDir * back;
                return StoryFX.Ground(q, out var g, out _, 2f) ? g : q;
            }
            if (isFuel)
            {
                StoryFX.Prop("FuelDrum", Wall(-1.3f, 0.4f), rot * Quaternion.Euler(0f, 30f, 0f), tent, false);
                StoryFX.Prop("FuelDrumOlive", Wall(-2.1f, 0.2f), rot * Quaternion.Euler(0f, -50f, 0f), tent, false);
            }
            else
            {
                StoryFX.Prop("CableReel", Wall(-1.5f, 0.3f), rot * Quaternion.Euler(0f, 90f, 0f), tent, false);
                StoryFX.Prop("JunctionBox", Wall(1.4f, 0.5f), rot, tent, false);
            }
            // a small lamp so the find reads in the dark
            var l = new GameObject("SearchLamp").AddComponent<Light>(); l.transform.SetParent(tent, true);
            l.transform.position = spot + Vector3.up * 2.1f; l.type = LightType.Point; l.range = 4f; l.intensity = 1f;
            l.color = new Color(1f, 0.78f, 0.45f); l.shadows = LightShadows.None;
        }
    }
}
