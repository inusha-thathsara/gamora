using UnityEngine;
using Gamora.Core;
using UnityEngine.SceneManagement;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Runs in EVERY gameplay scene without being placed in it (so teammates' scene files are never edited):
    /// - loads the scene's extra dressing (denser plants, rocks...) from Resources/MadushaWorld/&lt;Scene&gt;_Dressing
    /// - applies the scene's look profile (fog, light, surface colours, cheaper shadows)
    /// - plays the first-person arrival intro (walk in / wake up + title card)
    /// - adds the small hand "reach" movement when the player grabs or uses something
    /// </summary>
    public class MadushaWorldFlow : MonoBehaviour
    {
        public const string Folder = "MadushaWorld/";
        static bool _hooked;
        static string _lastScene;
        static readonly System.Collections.Generic.HashSet<string> Visited = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            _hooked = false; _lastScene = null; Visited.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            if (!_hooked) { SceneManager.sceneLoaded += OnLoaded; _hooked = true; }
            Setup(SceneManager.GetActiveScene());
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) { if (mode == LoadSceneMode.Single) Setup(scene); }

        static void Setup(Scene scene)
        {
            if (FindAnyObjectByType<MadushaWorldFlow>() != null) return;
            bool reloaded = _lastScene == scene.name;          // retry / respawn reload: no intro again
            string prev = _lastScene;
            _lastScene = scene.name;
            var go = new GameObject("MadushaWorldFlow");
            go.AddComponent<MadushaWorldFlow>().Init(scene.name, reloaded, prev);
        }

        // ---- tracer: why did a scene get replaced? (writes one line to the Unity log) ----
        float _born; string _scene;
        void OnDestroy()
        {
            if (string.IsNullOrEmpty(_scene)) return;
            var st = FindAnyObjectByType<PlayerStats>(); var f = FindAnyObjectByType<FirstPersonController>();
            Debug.Log($"[Madusha] leaving '{_scene}' after {Time.realtimeSinceStartup - _born:0.0}s | player {(f != null ? f.transform.position.ToString("F1") : "-")} " +
                      $"hp {(st != null ? st.Health.ToString("0") : "-")} dead {(st != null && st.IsDead)} | timeScale {Time.timeScale} | resuming {ResumeState.Resuming} | " +
                      $"towerActivated {QuestState.TowerActivated} escaped {QuestState.Escaped}");
        }

        public SceneLookProfile Profile { get; private set; }
        public static System.Collections.Generic.IEnumerable<string> VisitedScenes => Visited;
        public static void RestoreVisited(System.Collections.Generic.IEnumerable<string> scenes) { Visited.Clear(); foreach (var s in scenes) if (!string.IsNullOrEmpty(s)) Visited.Add(s); }
        public static void ForgetVisited() => Visited.Clear();

        void Init(string sceneName, bool reloaded, string prevScene)
        {
            _scene = sceneName; _born = Time.realtimeSinceStartup;
            Debug.Log($"[Madusha] entering '{sceneName}' (from '{prevScene}', reload {reloaded}, resuming {ResumeState.Resuming})");
            if (ResumeState.Resuming) reloaded = true;                          // Continue: straight back in, no arrival cutscene
            Profile = Resources.Load<SceneLookProfile>(Folder + sceneName + "_Look");

            var dressing = Resources.Load<GameObject>(Folder + sceneName + "_Dressing");
            Transform dressingRoot = null;
            if (dressing != null)
            {
                var d = Instantiate(dressing);
                d.name = "MadushaDressing";
                dressingRoot = d.transform;
                // an invisible wall must never sit around something you use with [E] (it would block the interaction)
                var bounds = d.transform.Find("PlayAreaBounds");
                if (bounds != null)
                {
                    var usable = new System.Collections.Generic.List<Vector3>();
                    foreach (var mb in FindObjectsByType<MonoBehaviour>()) if (mb is Gamora.World.IInteractable) usable.Add(mb.transform.position);
                    foreach (var col in bounds.GetComponentsInChildren<BoxCollider>())
                    {
                        var b = col.bounds; b.Expand(new Vector3(4f, 0f, 4f));
                        foreach (var p in usable) if (b.Contains(new Vector3(p.x, b.center.y, p.z))) { col.enabled = false; break; }
                    }
                }
            }
            DressingGrounding.GroundScatter(gameObject.scene, dressingRoot);
            if (sceneName == "Beach")
            {
                // the realistic beach (sea, sky, sand, plants, shipwreck); the older ocean is the fallback if it was never built
                if (BeachRealism.Apply(gameObject, dressingRoot)) Profile = BeachRealism.Tune(Profile);
                else gameObject.AddComponent<BeachOcean>();
            }

            if (Profile != null) ApplyLook(Profile);
            CinematicLook.Apply(Profile);
            if (sceneName == "TowerSite")                                      // the summit: clearer air, less blue haze, no heavy grain
            {
                CinematicLook.I?.Clear();
                RenderSettings.fogDensity *= 0.55f;
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.45f, 0.47f, 0.5f), 0.5f);
            }

            var fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc == null)                                                        // main menu
            {
                if (sceneName == "MainMenu") gameObject.AddComponent<MadushaMainMenu>();
                return;
            }

            if (Profile != null && Profile.rain > 0.01f && sceneName != "Jungle")      // the jungle has its own rain
            {
                var rain = new GameObject("MadushaRain").AddComponent<JungleRain>();
                rain.forceIntensity = Profile.rain; rain.announce = false;
                rain.dropMaterial = Resources.Load<Material>(Folder + "RainDrop");
            }
            gameObject.AddComponent<IslandMap>();                                   // [M] map, once it has been found in the cave
            if (sceneName == "Jungle") IslandMap.PlaceMapInCave();

            if (FindAnyObjectByType<MadushaInventoryUI>() == null) new GameObject("MadushaBag").AddComponent<MadushaInventoryUI>();   // eat / drop + journal in every scene

            var hands = fpc.GetComponentInChildren<FirstPersonHands>(true);
            var cam = hands != null ? hands.gameObject : (Camera.main != null ? Camera.main.gameObject : null);
            if (cam != null && cam.GetComponent<GrabReach>() == null) cam.AddComponent<GrabReach>();

            if (Profile != null && Profile.arrival != ArrivalStyle.None && !reloaded)
            {
                bool firstVisit = Visited.Add(sceneName);
                // prologue / journey map / establishing shot, then the wake-up (first visit) or walk-in (coming back)
                gameObject.AddComponent<CutsceneDirector>().Begin(fpc, Profile, sceneName, prevScene, firstVisit);
            }

            if (sceneName == "Beach" && !RealisticSea.Active) gameObject.AddComponent<OffshoreMist>();
            if (sceneName == "Jungle") gameObject.AddComponent<JungleEdgeMist>();
            if (sceneName == "ArmyCamp")
            {
                var headlands = Instantiate(Resources.Load<GameObject>(Folder + "CampHeadlands"), Vector3.zero, Quaternion.identity, transform);
                var rocks = Resources.Load<GameObject>(Folder + "Prologue_Rocks");
                var rockMaterial = rocks.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
                foreach (var surface in headlands.GetComponentsInChildren<MeshRenderer>())
                    surface.sharedMaterial = rockMaterial;
            }

            // next-step marker, easier radio tuner, camp life, and the save for the main menu's CONTINUE
            if (sceneName == "Beach" || sceneName == "ArmyCamp" || sceneName == "TowerSite") gameObject.AddComponent<ObjectiveGuide>();
            if (sceneName == "TowerSite")
            {
                gameObject.AddComponent<TunerAssist>();
                gameObject.AddComponent<TowerVista>();
            }
            gameObject.AddComponent<VitalsGuard>();
            CampLife.Add(sceneName);
            if (sceneName == "Beach" || !string.IsNullOrEmpty(prevScene)) GameSave.OnSceneStarted(sceneName, Visited);   // (pressing Play inside a later scene for testing is not saved)

            // the last chapters: breathing / cold / falls everywhere, the tower story, the rescue and the ending
            gameObject.AddComponent<SurvivalFX>();
            if (sceneName == "Beach" || sceneName == "Jungle" || sceneName == "ArmyCamp" || sceneName == "TowerSite") gameObject.AddComponent<ResumeState>();
            if (sceneName == "TowerSite") gameObject.AddComponent<TowerStory>();
            if (sceneName == "Jungle" || sceneName == "ArmyCamp") gameObject.AddComponent<BatterySpots>();
            if (sceneName == "ArmyCamp") { RescueFlow.Begin(gameObject); gameObject.AddComponent<CampSearch>(); gameObject.AddComponent<BridgeGap>(); gameObject.AddComponent<BridgeFall>(); }
        }

        static void ApplyLook(SceneLookProfile p)
        {
            if (p.overrideFog)
            {
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = p.fogColor; RenderSettings.fogDensity = p.fogDensity;
            }
            if (p.overrideAmbient)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = p.ambientColor;
            }
            if (!Mathf.Approximately(p.sunIntensityScale, 1f))
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) l.intensity *= p.sunIntensityScale;

            bool tint = p.tints != null && p.tints.Count > 0;
            var copies = new System.Collections.Generic.Dictionary<Material, Material>();   // one copy per material, so batching still works
            foreach (var r in FindObjectsByType<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                var size = r.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < p.noShadowBelow)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!tint) continue;
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    var m = shared[i]; if (m == null) continue;
                    foreach (var t in p.tints)
                    {
                        if (string.IsNullOrEmpty(t.materialName) || m.name.IndexOf(t.materialName, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!copies.TryGetValue(m, out var copy))
                        {
                            copy = new Material(m) { name = m.name + " (Madusha)" };     // runtime copy: the asset is untouched
                            if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", t.color);
                            else copy.color = t.color;
                            copies[m] = copy;
                        }
                        shared[i] = copy; changed = true; break;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }
    }
}
