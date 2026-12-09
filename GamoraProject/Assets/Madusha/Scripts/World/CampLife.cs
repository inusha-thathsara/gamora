using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gamora.Madusha
{
    /// <summary>
    /// Brings the abandoned Army Camp / Tower site to life at runtime (nothing in the team's scenes is changed):
    /// - Army Camp: a dying campfire in front of the first tent (flames, embers, light, crackle) and two soldiers'
    ///   notes on the tent tables that tell the player what to do (fuel + cable, the tower repair order).
    /// - Tower site: the repair checklist note next to the start of the summit, for anyone who gets lost.
    /// </summary>
    public class CampLife : MonoBehaviour
    {
        public static void Add(string scene)
        {
            if (scene != "ArmyCamp" && scene != "TowerSite") return;
            new GameObject("MadushaCampLife").AddComponent<CampLife>()._scene = scene;
        }

        string _scene;

        System.Collections.IEnumerator Start()
        {
            yield return null;                                         // the dressing (tents) is spawned first
            if (_scene == "ArmyCamp") ArmyCamp(); else TowerSite();
        }

        void ArmyCamp()
        {
            Transform tents = null;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == "MadushaDressing") { tents = go.transform.Find("Tents"); break; }
            if (tents == null || tents.childCount == 0) return;

            int n = 0;
            foreach (Transform tent in tents)
            {
                if (!tent.gameObject.activeInHierarchy) continue;
                var table = tent.Find("Map");
                if (table == null) continue;
                if (n == 0) Note(table.position + Vector3.up * 0.02f, tent.rotation, "Supply log - Cpl. Silva",
                    "Day 12.\nThe last fuel can and the spare power cable are locked in the SUPPLY SHED, across the rope bridge.\n\nThe relay tower on the summit needs both.\nIf anyone reads this: the trail north goes up to the tower.");
                else if (n == 1) Note(table.position + Vector3.up * 0.02f, tent.rotation, "Tower repair card",
                    "RELAY TOWER - RESTART ORDER\n\n1. Fuel the generator\n2. Splice the power cable onto its terminal block\n   (colours on the sticker), then pull-start it\n3. Breaker box: MAIN OFF first! Then swap the blown fuse\n4. Match the Rescue Band wave on the radio console\n   (the card is in the radio shack)\n5. Press the red button and SEND\n\nThen get to the helipad. They will come.");
                n++;
            }
            var first = tents.GetChild(0);
            var fire = first.position + first.forward * 5.5f;
            if (Physics.Raycast(fire + Vector3.up * 5f, Vector3.down, out var g, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) fire = g.point;
            Campfire(fire);
        }

        void TowerSite()
        {
            var fpc = FindAnyObjectByType<Gamora.Player.FirstPersonController>();
            if (fpc == null) return;
            var p = fpc.transform.position + fpc.transform.forward * 3f + fpc.transform.right * 1.5f;
            if (!Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var g, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            Note(g.point + Vector3.up * 0.02f, Quaternion.Euler(0f, fpc.transform.eulerAngles.y, 0f), "Tower repair card",
                "RELAY TOWER - RESTART ORDER\n\n1. Fuel the generator\n2. Splice the power cable onto its terminal block\n   (colours on the sticker), then pull-start it\n3. Breaker box: MAIN OFF first! Then swap the blown fuse\n4. Match the Rescue Band wave on the radio console\n   (the card is in the radio shack)\n5. Press the red button and SEND\n\nFollow the gold marker - [G] hides it.");
        }

        // ---------- helpers ----------
        public static GameObject Note(Vector3 pos, Quaternion rot, string title, string body)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "SoldierNote";
            go.transform.SetPositionAndRotation(pos + Vector3.up * 0.006f, rot * Quaternion.Euler(0f, Random.Range(-15f, 15f), 0f));
            go.transform.localScale = new Vector3(0.24f, 0.012f, 0.32f);
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh != null) { var m = new Material(sh); m.SetColor("_BaseColor", new Color(0.92f, 0.87f, 0.72f)); go.GetComponent<Renderer>().sharedMaterial = m; }
            var box = go.GetComponent<BoxCollider>(); box.size = new Vector3(2.5f, 25f, 2f);   // easy to aim at
            var note = go.AddComponent<NotePickup>(); note.title = title; note.body = body;
            var lg = new GameObject("Glow"); lg.transform.SetParent(go.transform, false); lg.transform.position = pos + Vector3.up * 0.5f;
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.85f, 0.55f); l.range = 1.6f; l.intensity = 0.8f; l.shadows = LightShadows.None;
            return go;
        }

        void Campfire(Vector3 at)
        {
            var root = new GameObject("Campfire").transform; root.position = at;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var wood = sh != null ? new Material(sh) : null; if (wood != null) wood.SetColor("_BaseColor", new Color(0.22f, 0.14f, 0.08f));
            var stone = sh != null ? new Material(sh) : null; if (stone != null) stone.SetColor("_BaseColor", new Color(0.35f, 0.34f, 0.32f));
            for (int i = 0; i < 4; i++)                                                     // crossed logs
            {
                var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(log.GetComponent<Collider>());
                log.transform.SetParent(root, false); log.transform.localPosition = Vector3.up * 0.12f;
                log.transform.localRotation = Quaternion.Euler(80f, i * 45f, 0f); log.transform.localScale = new Vector3(0.12f, 0.45f, 0.12f);
                if (wood != null) log.GetComponent<Renderer>().sharedMaterial = wood;
            }
            for (int i = 0; i < 9; i++)                                                     // stone ring
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(root, false); float a = i / 9f * Mathf.PI * 2f;
                s.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.6f, 0.06f, Mathf.Sin(a) * 0.6f); s.transform.localScale = new Vector3(0.26f, 0.16f, 0.22f);
                if (stone != null) s.GetComponent<Renderer>().sharedMaterial = stone;
            }
            var col = root.gameObject.AddComponent<CapsuleCollider>(); col.radius = 0.6f; col.height = 0.5f; col.center = Vector3.up * 0.25f;
            var dropMat = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop");
            Flames(root, dropMat, false); Flames(root, dropMat, true);
            var lg = new GameObject("FireLight"); lg.transform.SetParent(root, false); lg.transform.localPosition = Vector3.up * 0.8f;
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.2f); l.range = 9f; l.intensity = 2.5f; l.shadows = LightShadows.None;
            var ff = lg.AddComponent<FlameFlicker>(); ff.flameLight = l; ff.baseIntensity = 2.5f; ff.flicker = 0.4f; ff.animateFlameMesh = false;
            var src = root.gameObject.AddComponent<AudioSource>(); src.clip = Crackle(); src.loop = true; src.spatialBlend = 1f; src.minDistance = 2f; src.maxDistance = 18f; src.volume = 0.6f; src.Play();
        }

        static void Flames(Transform root, Material mat, bool embers)
        {
            var g = new GameObject(embers ? "Embers" : "Flames"); g.transform.SetParent(root, false); g.transform.localPosition = Vector3.up * 0.15f;
            g.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = embers ? 2.2f : 0.7f; main.startSpeed = embers ? 1.2f : 0.9f;
            main.startSize = embers ? 0.04f : 0.35f;
            main.startColor = embers ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.35f, 0.05f))
                                     : new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f, 0.9f), new Color(1f, 0.35f, 0.05f, 0.8f));
            var em = ps.emission; em.rateOverTime = embers ? 6f : 28f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = embers ? 25f : 12f; sh.radius = 0.22f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, embers ? 0.5f : 0.1f));
            var r = g.GetComponent<ParticleSystemRenderer>(); if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        static AudioClip Crackle()
        {
            const int SR = 22050; int n = SR * 4; var d = new float[n]; var rng = new System.Random(8); float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)rng.NextDouble() * 2f - 1f; lp += 0.05f * (w - lp);
                float s = lp * 0.5f;                                                        // soft roar
                if (rng.NextDouble() < 0.0009) { int len = rng.Next(60, 400); float a = 0.3f + (float)rng.NextDouble() * 0.5f; for (int k = 0; k < len && i + k < n; k++) d[i + k] += ((float)rng.NextDouble() * 2f - 1f) * a * (1f - k / (float)len); }
                d[i] += s;
            }
            int f = SR / 4; for (int i = 0; i < f; i++) { float k = i / (float)f; d[i] = d[i] * k + d[n - f + i] * (1f - k); }
            var c = AudioClip.Create("Campfire", n - f, 1, SR, false); var o = new float[n - f]; System.Array.Copy(d, o, n - f); c.SetData(o, 0); return c;
        }
    }
}
