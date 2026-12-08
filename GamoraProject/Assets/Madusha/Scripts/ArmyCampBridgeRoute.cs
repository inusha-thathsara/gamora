using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gamora.Madusha
{
    /// <summary>
    /// The jungle objective sends the player out of the cave and across a bridge to the Army Camp,
    /// but the only scene exit used to sit hidden at the back of the cave. This builds a lit
    /// wooden bridge just outside the cave mouth with an exit at its far end.
    /// </summary>
    public static class ArmyCampBridgeRoute
    {
        const string RootName = "ArmyCampBridge";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= BuildIfNeeded;
            SceneManager.sceneLoaded += BuildIfNeeded;
        }

        static void BuildIfNeeded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Jungle") return;
            if (GameObject.Find(RootName) != null) return;

            var entrance = GameObject.Find("CaveEntrance");
            var mouth = GameObject.Find("CaveMouth_Overgrown");
            if (entrance == null && mouth == null) return;

            Vector3 origin = entrance != null ? entrance.transform.position : mouth.transform.position;
            Vector3 outDir = mouth != null ? mouth.transform.forward : Vector3.back;
            outDir.y = 0f;
            if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.back;
            outDir.Normalize();

            var buried = GameObject.Find("CaveExit");

            var root = new GameObject(RootName);
            var wood = MakeMaterial(new Color(0.40f, 0.24f, 0.10f), 0.12f, Color.black);
            var rope = MakeMaterial(new Color(0.62f, 0.52f, 0.32f), 0.2f, Color.black);
            var glow = MakeMaterial(new Color(1f, 0.55f, 0.15f), 0.4f, new Color(1f, 0.42f, 0.08f) * 4f);

            Vector3 intoCave = Vector3.right;
            if (buried != null)
            {
                intoCave = buried.transform.position - origin;
                intoCave.y = 0f;
                if (intoCave.sqrMagnitude > 0.01f) intoCave.Normalize();
            }

            var points = BuildPoints(origin, outDir, intoCave);
            for (int i = 0; i < points.Count - 1; i++)
                Deck(root.transform, points[i], points[i + 1], 3.4f, wood);

            for (int i = 0; i < points.Count; i += 2)
            {
                Vector3 ahead = i < points.Count - 1 ? points[i + 1] - points[i] : points[i] - points[i - 1];
                ahead.y = 0f;
                if (ahead.sqrMagnitude < 0.01f) ahead = outDir;
                Vector3 side = Vector3.Cross(ahead.normalized, Vector3.up);
                Post(root.transform, points[i], side, 1.55f, wood);
                Post(root.transform, points[i], -side, 1.55f, wood);
                if (i + 2 < points.Count)
                {
                    Rail(root.transform, points[i], points[i + 2], side, 1.55f, 0.95f, rope);
                    Rail(root.transform, points[i], points[i + 2], -side, 1.55f, 0.95f, rope);
                }
                if (i % 4 == 0) Lantern(root.transform, points[i], side, glow);
            }

            Sign(root.transform, points[0], points.Count > 3 ? points[3] - points[0] : outDir, wood);

            var end = points[points.Count - 1];
            var gate = new GameObject("ArmyCampGate");
            gate.transform.SetParent(root.transform, false);
            gate.transform.position = end + Vector3.up * 0.2f;
            gate.AddComponent<BoxCollider>();
            var exit = gate.AddComponent<SceneExit>();
            exit.sceneName = "ArmyCamp";
            exit.requiredItem = "fuse";
            exit.missingMessage = "The tower fuse is still in the cave. I should go back for it before crossing.";
            exit.leavingMessage = "Heading across the bridge to the Army Camp...";

            var beacon = new GameObject("CampBeacon");
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.position = end + Vector3.up * 2.4f;
            var light = beacon.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.25f);
            light.range = 28f;
            light.intensity = 6f;
            light.shadows = LightShadows.None;
        }

        static List<Vector3> BuildPoints(Vector3 origin, Vector3 outDir, Vector3 intoCave)
        {
            var points = new List<Vector3>();
            Vector3 cursor = origin + outDir * 4f;
            cursor.y = Ground(cursor) + 0.16f;
            points.Add(cursor);

            for (int i = 0; i < 4; i++)
            {
                cursor += outDir * 2f;
                cursor.y = Ground(cursor) + 0.16f;
                points.Add(cursor);
            }

            Vector3 left = Vector3.Cross(outDir, Vector3.up).normalized;
            Vector3 span = PickSpan(cursor, -left, outDir, left, intoCave);
            float deck = cursor.y;

            for (int i = 1; i <= 4; i++)
            {
                cursor += span * 2f;
                float ramp = deck + 1.5f * (i / 4f);
                cursor.y = Mathf.Max(ramp, Ground(cursor) + 0.2f);
                points.Add(cursor);
            }

            float crest = cursor.y;
            for (int i = 0; i < 8; i++)
            {
                cursor += span * 2f;
                cursor.y = Mathf.Max(crest, Ground(cursor) + 0.2f);
                points.Add(cursor);
            }

            float landing = Ground(cursor + span * 8f) + 0.16f;
            for (int i = 1; i <= 4; i++)
            {
                cursor += span * 2f;
                cursor.y = Mathf.Lerp(crest, landing, i / 4f);
                cursor.y = Mathf.Max(cursor.y, Ground(cursor) + 0.16f);
                points.Add(cursor);
            }

            return points;
        }

        static Vector3 PickSpan(Vector3 from, Vector3 prefer, Vector3 alt, Vector3 fallback, Vector3 intoCave)
        {
            float preferCost = Climb(from, prefer, intoCave);
            float altCost = Climb(from, alt, intoCave);
            float fallbackCost = Climb(from, fallback, intoCave);
            if (preferCost <= altCost && preferCost <= fallbackCost) return prefer;
            if (altCost <= fallbackCost) return alt;
            return fallback;
        }

        static float Climb(Vector3 from, Vector3 dir, Vector3 intoCave)
        {
            float cost = Mathf.Max(0f, Vector3.Dot(dir, intoCave)) * 80f;
            float previous = Ground(from);
            for (int i = 1; i <= 12; i++)
            {
                float height = Ground(from + dir * (i * 2f));
                float rise = height - previous;
                if (rise > 3.5f) cost += 20f;
                cost += Mathf.Abs(rise);
                previous = height;
                Vector3 p = from + dir * (i * 2f);
                if (p.x < 8f || p.z < 8f || p.x > 142f || p.z > 142f) cost += 30f;
            }
            return cost;
        }

        static float Ground(Vector3 world)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return world.y;
            return terrain.SampleHeight(world) + terrain.transform.position.y;
        }

        static void Deck(Transform parent, Vector3 a, Vector3 b, float width, Material material)
        {
            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "Plank";
            plank.transform.SetParent(parent, true);
            Vector3 delta = b - a;
            plank.transform.position = (a + b) * 0.5f;
            plank.transform.rotation = Quaternion.LookRotation(delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward, Vector3.up);
            plank.transform.localScale = new Vector3(width, 0.14f, Mathf.Max(0.4f, delta.magnitude + 0.08f));
            plank.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void Post(Transform parent, Vector3 at, Vector3 side, float distance, Material material)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.transform.SetParent(parent, true);
            post.transform.position = at + side * distance + Vector3.up * 0.7f;
            post.transform.localScale = new Vector3(0.16f, 1.5f, 0.16f);
            post.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void Rail(Transform parent, Vector3 a, Vector3 b, Vector3 side, float distance, float height, Material material)
        {
            Vector3 from = a + side * distance + Vector3.up * height;
            Vector3 to = b + side * distance + Vector3.up * height;
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "Rail";
            rail.transform.SetParent(parent, true);
            Vector3 delta = to - from;
            rail.transform.position = (from + to) * 0.5f;
            if (delta.sqrMagnitude > 0.01f)
                rail.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            rail.transform.localScale = new Vector3(0.08f, 0.08f, Mathf.Max(0.4f, delta.magnitude));
            rail.GetComponent<Renderer>().sharedMaterial = material;
            Object.Destroy(rail.GetComponent<Collider>());
        }

        static void Lantern(Transform parent, Vector3 at, Vector3 side, Material glow)
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "Lantern";
            lamp.transform.SetParent(parent, true);
            lamp.transform.position = at + side * 1.7f + Vector3.up * 1.55f;
            lamp.transform.localScale = Vector3.one * 0.28f;
            lamp.GetComponent<Renderer>().sharedMaterial = glow;
            Object.Destroy(lamp.GetComponent<Collider>());

            var lightGo = new GameObject("LanternLight");
            lightGo.transform.SetParent(lamp.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.28f);
            light.range = 14f;
            light.intensity = 3.2f;
            light.shadows = LightShadows.None;
        }

        static void Sign(Transform parent, Vector3 at, Vector3 forward, Material wood)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "ArmyCampSign";
            board.transform.SetParent(parent, true);
            board.transform.position = at + Vector3.up * 2.1f + forward * 1.2f;
            board.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            board.transform.localScale = new Vector3(2.4f, 0.7f, 0.08f);
            board.GetComponent<Renderer>().sharedMaterial = wood;

            var textGo = new GameObject("SignText");
            textGo.transform.SetParent(parent, true);
            textGo.transform.position = board.transform.position - forward * 0.2f;
            textGo.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);
            textGo.transform.localScale = Vector3.one * 0.18f;
            var text = textGo.AddComponent<TextMesh>();
            text.text = "ARMY CAMP  →";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.4f;
            text.fontSize = 56;
            text.color = new Color(1f, 0.9f, 0.55f);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                        ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        static Material MakeMaterial(Color color, float smoothness, Color emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            material.color = color;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.01f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return material;
        }
    }
}
