using System;
using System.Collections;
using UnityEngine;
using Gamora.Core;
using Random = UnityEngine.Random;

namespace Gamora.Madusha
{
    /// <summary>
    /// The shipwreck at the start of the game, filmed around a ship that really floats on the storm waves:
    /// low beside the bow - chasing the stern lanterns - on deck as lightning shows the reef - the crash.
    /// CutsceneDirector plays it; everything is put back afterwards (also when the player skips).
    /// </summary>
    public static class StormPrologue
    {
        public static bool Ready { get { var s = BeachRealismSet.Load(); return RealisticSea.Active && s != null && s.StormReady; } }

        public static IEnumerator Play(Transform host, Camera cam, Vector3 reefAt, Vector3 toShore, MadushaScreenFX fx, Action<Action> onEnd, Action say, Action<float, float> thunder)
        {
            var set = BeachRealismSet.Load(); var side = Vector3.Cross(Vector3.up, toShore); var ct = cam.transform;
            // ---- night and storm
            var sun = RenderSettings.sun; Quaternion sunRot = sun != null ? sun.transform.rotation : Quaternion.identity; float sunI = sun != null ? sun.intensity : 0f; var sunC = sun != null ? sun.color : Color.white;
            onEnd(() =>
            {
                if (sun != null) { sun.transform.rotation = sunRot; sun.intensity = sunI; sun.color = sunC; }
                SeaWaves.SetStorm(0f); if (RealisticSea.I != null) RealisticSea.I.ApplySky(SkyLook.Day);
                Time.timeScale = 1f;
            });
            const float Moon = 1.25f;
            if (sun != null) { sun.color = new Color(0.60f, 0.74f, 1f); sun.intensity = Moon; sun.transform.rotation = Quaternion.LookRotation(-toShore * 0.8f + side * 0.75f + Vector3.down * 0.62f); }
            SeaWaves.SetStorm(1f, toShore); RealisticSea.I.ApplySky(SkyLook.Storm);
            if (CinematicLook.I != null) CinematicLook.I.SetStorm(0.1f);
            cam.clearFlags = CameraClearFlags.Skybox; cam.farClipPlane = 900f; cam.fieldOfView = 48f;

            var rain = host.gameObject.AddComponent<JungleRain>(); rain.forceIntensity = 1f; rain.announce = false; rain.dropMaterial = Resources.Load<Material>(MadushaWorldFlow.Folder + "RainDrop");
            onEnd(() => { if (rain) UnityEngine.Object.Destroy(rain); foreach (Transform t in host) if (t.name == "RainDrops" || t.name == "LightningFlash") UnityEngine.Object.Destroy(t.gameObject); });

            reefAt.y = SeaWaves.Level;
            var reef = UnityEngine.Object.Instantiate(set.stormReef, reefAt, Quaternion.LookRotation(toShore)); onEnd(() => { if (reef) UnityEngine.Object.Destroy(reef); });
            var start = reefAt - toShore * 74f; start.y = SeaWaves.Height(start) + 0.3f;
            var ship = StormShip.Spawn(set, start, toShore); onEnd(() => { if (ship) UnityEngine.Object.Destroy(ship.gameObject); });
            ship.Hit = p =>
            {
                fx.WhiteFlash(0.22f); thunder(1f, 0.5f);
                Play2D("MadushaSfx/tower_collapse", 1f); AudioLibrary.Play2D("Storm/sfx_thunder_crack_02", 0.9f, 0.6f, 0.7f);
            };

            // ---- lightning: a flash in the clouds, the whole sea lit from that side for an instant
            float nextBolt = Time.time + 2.2f, bolt = 0f; Quaternion boltRot = Quaternion.identity; var moonRot = sun != null ? sun.transform.rotation : Quaternion.identity;
            void Bolt(float power, Vector3 from)
            {
                bolt = power; from.y = 0f; from.Normalize(); boltRot = Quaternion.LookRotation(-from * 0.8f + Vector3.down * 0.6f);
                RealisticSea.I?.Flash(power * 1.5f, from + Vector3.up * 0.35f); thunder(0.55f + 0.35f * power, Random.Range(0.8f, 1.05f));
            }
            void Weather()
            {
                if (Time.time > nextBolt) { nextBolt = Time.time + Random.Range(1.9f, 3.4f); Bolt(Random.Range(0.6f, 1f), ct.forward + ct.right * Random.Range(-0.9f, 0.9f)); }
                bolt = Mathf.Max(0f, bolt - Time.deltaTime * 2.6f);
                if (sun == null) return;
                float k = bolt * (0.65f + 0.35f * Mathf.Sin(Time.time * 63f));
                sun.intensity = Mathf.Lerp(Moon, 2.5f, k); sun.transform.rotation = k > 0.12f ? boltRot : moonRot;
            }
            Vector3 Ship() => ship.transform.position;
            float Gap() => Vector3.Dot(reefAt - Ship(), toShore);
            void Look(Vector3 at, float speed, float roll) => ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(at - ct.position) * Quaternion.Euler(0f, 0f, roll), speed >= 100f ? 1f : 1f - Mathf.Exp(-speed * Time.deltaTime));

            // the first shot is out on the open sea: the ends of the beach must not reach into the picture (wide screens)
            var land = new System.Collections.Generic.List<Renderer>();
            foreach (var skin in UnityEngine.Object.FindObjectsByType<GroundSkin>()) if (skin.targetPath.EndsWith("BeachTerrain", StringComparison.Ordinal)) foreach (var r in skin.GetComponentsInChildren<Renderer>()) if (r.enabled) land.Add(r);
            var ground = GameObject.Find("BeachTerrain"); if (ground != null && ground.TryGetComponent<Renderer>(out var gr) && gr.enabled) land.Add(gr);
            var plants = GameObject.Find("Beach Nature (realistic)");
            void Land(bool on) { foreach (var r in land) if (r) r.enabled = on; if (plants) plants.SetActive(on); }
            if (plants != null) { onEnd(() => Land(true)); Land(false); }           // (with the original plants the land stays: they would float in the air)

            yield return new WaitForSeconds(1.3f);                                   // the ship finds its place on the waves while the screen is black
            say();

            // ---- shot 1: low over the water, the ship climbs a wave towards us
            var c = Ship() + toShore * 25f + side * 13.5f; c.y = SeaWaves.Height(c) + 1.5f; ct.position = c; Look(Ship() + Vector3.up * 4.4f, 100f, 0f);
            fx.StartCoroutine(fx.FadeTo(0f, 1.1f));
            for (float t = 0f; t < 5.6f && Gap() > 40f; t += Time.deltaTime)
            {
                c += toShore * (2.1f * Time.deltaTime); c.y = Mathf.Max(Mathf.Lerp(c.y, SeaWaves.Height(c) + 1.5f, 1f - Mathf.Exp(-2.4f * Time.deltaTime)), SeaWaves.Height(c) + 0.55f);
                ct.position = c + Shake(0.05f, t); Look(Ship() + Vector3.up * 4.2f, 5f, Mathf.Sin(t * 1.1f) * 2.5f); Weather(); yield return null;
            }

            // ---- shot 2: behind the stern lanterns, climbing and dropping with the ship
            var back = -toShore * 19f + side * 6.5f; c = Ship() + back; float cy = SeaWaves.Height(c) + 5.4f; ct.position = new Vector3(c.x, cy, c.z); Look(Ship() + toShore * 9f + Vector3.up * 3.2f, 100f, 0f);
            Land(true); Bolt(1f, toShore);
            for (float t = 0f; t < 4.4f && Gap() > 25f; t += Time.deltaTime)
            {
                c = Ship() + back + side * (t * 0.5f); cy = Mathf.Max(Mathf.Lerp(cy, SeaWaves.Height(c) + 5.0f, 1f - Mathf.Exp(-1.6f * Time.deltaTime)), SeaWaves.Height(c) + 1.4f);
                ct.position = new Vector3(c.x, cy, c.z) + Shake(0.09f, t); Look(Ship() + toShore * 9f + Vector3.up * 3.0f, 4f, Mathf.Sin(t * 1.4f) * 3f); Weather(); yield return null;
            }

            // ---- shot 3: on the quarterdeck, the reef comes out of the dark
            ship.Speed = 6.2f; cam.fieldOfView = 62f; cam.nearClipPlane = 0.08f; bool seen = false;
            for (float t = 0f; t < 3.6f && Gap() > 14.5f && !ship.Broken; t += Time.deltaTime)
            {
                var s = ship.transform; ct.position = s.TransformPoint(new Vector3(0.95f, 3.05f, -4.7f)) + Shake(0.05f, t);
                ct.rotation = Quaternion.Slerp(s.rotation, Quaternion.LookRotation(s.forward), 0.45f) * Quaternion.Euler(5f + Mathf.Sin(t * 2.1f) * 1.2f, -3.5f + Mathf.Sin(t * 1.3f) * 2f, 0f);
                if (!seen && t > 0.7f) { seen = true; Bolt(1f, side * 0.6f - toShore); nextBolt = Time.time + 1.3f; }
                Weather(); yield return null;
            }

            // ---- shot 4: the crash, from the rocks
            cam.fieldOfView = 52f; cam.nearClipPlane = 0.1f;
            c = reefAt + side * 15.5f - toShore * 13.5f; c.y = SeaWaves.Level + 3.4f; ct.position = c; Look(Ship() + toShore * 5f + Vector3.up * 3.4f, 100f, 0f); Bolt(1f, side + toShore * 0.4f);
            for (float t = 0f; t < 4f && !ship.Broken; t += Time.deltaTime)
            {
                c.y = Mathf.Max(c.y, SeaWaves.Height(c) + 0.9f); ct.position = c + Shake(0.08f, t); Look(Ship() + toShore * 5f + Vector3.up * 3.6f, 4f, 0f); Weather(); yield return null;
            }
            if (!ship.Broken)
            {
                // no hard hit in time: break it anyway, behind a bright flash
                Debug.LogWarning("[Realistic beach] The ship did not hit the reef in time - playing the crash without the physics hit.");
                fx.WhiteFlash(0.9f); yield return new WaitForSeconds(0.05f);
                ship.BreakOnReef(reefAt); Look(Ship() + toShore * 3f + Vector3.up * 3.4f, 100f, 0f);
            }
            Bolt(1f, side - toShore * 0.5f); Time.timeScale = 0.62f; float shake = 0.75f;
            for (float t = 0f; t < 3.7f; t += Time.unscaledDeltaTime)
            {
                shake = Mathf.Lerp(shake, 0.12f, 1f - Mathf.Exp(-1.7f * Time.unscaledDeltaTime)); Time.timeScale = Mathf.Lerp(0.62f, 1f, Mathf.InverseLerp(1.2f, 2.4f, t));
                if (t > 2.9f) c.y -= Time.unscaledDeltaTime * 4.6f; else c.y = Mathf.Max(c.y, SeaWaves.Height(c) + 0.9f);                 // a wave takes the camera under
                ct.position = c + Shake(shake, t * 5f); Look(Ship() + toShore * 3f + Vector3.up * 3.4f, 3f, Mathf.Sin(t * 2f) * 4f * shake); Weather(); yield return null;
            }
            Time.timeScale = 1f;
            yield return fx.FadeTo(1f, 0.22f);
            AudioLibrary.Play2D("UI/sfx_heartbeat_short", 0.5f, 0.7f, 0.75f);
        }

        static void Play2D(string res, float volume)
        {
            var clip = Resources.Load<AudioClip>(res); if (clip == null) return;
            var g = new GameObject("OneShot"); var a = g.AddComponent<AudioSource>(); a.clip = clip; a.volume = volume; a.spatialBlend = 0f; a.Play(); UnityEngine.Object.Destroy(g, Mathf.Min(6f, clip.length + 0.2f));
        }

        static Vector3 Shake(float amount, float t) => new Vector3(Mathf.PerlinNoise(t * 3f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 3f) - 0.5f, Mathf.PerlinNoise(t * 3f, 7f) - 0.5f) * (amount * 2f);
    }
}
