using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// Automated performance run. On the main menu press Shift+F8: it loads every area in story order
    /// (Main menu, Beach, Jungle, Army Camp, Tower Site, Camp at night), waits for the player to get control,
    /// then records 14 seconds of frames per area (average FPS, 95th-percentile frame time, memory),
    /// plus how long each load and arrival took. The player can't be hurt and the creature doesn't hunt during the run.
    /// Results: Logs/LastSignal_bench.json in the project (Editor) or next to the game's .exe (build).
    /// Your save and Continue point are put back exactly as they were afterwards.
    /// </summary>
    public class Benchmark : MonoBehaviour
    {
        public static bool Running { get; private set; }
        const float SampleSeconds = 14f;

        [System.Serializable] public class Row { public string scene; public float avgFps, p95Ms, avgRamMiB, loadS = -1f, controlS = -1f; public int frames; }
        [System.Serializable] public class Report
        {
            public string mode, gpu, cpu, api, resolution, date, unity; public int cpuCores, ramMB, vramMB;
            public float peakRamMiB, sampleSeconds = SampleSeconds; public string ramKind;
            public List<Row> rows = new();
        }

        static Benchmark _i;
        string _status = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Running = false; _i = null; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_i != null) return;
            var go = new GameObject("MadushaBenchmark"); DontDestroyOnLoad(go); _i = go.AddComponent<Benchmark>();
        }

        void Start()
        {
            if (Running || SceneManager.GetActiveScene().name != "MainMenu") return;
            // a file named run_benchmark in the project's Temp folder (or next to the .exe) starts a run by itself
            string flag = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", Application.isEditor ? "Temp" : "", "run_benchmark"));
            if (System.IO.File.Exists(flag)) { try { System.IO.File.Delete(flag); } catch { } StartCoroutine(Run()); }
        }

        public static void StartFromMenu()
        {
            if (_i != null && !Running && SceneManager.GetActiveScene().name == "MainMenu")
                _i.StartCoroutine(_i.Run());
        }

#endif
        void OnGUI()
        {
            if (string.IsNullOrEmpty(_status)) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold }; st.normal.textColor = new Color(1f, 0.85f, 0.3f);
            GUI.Label(new Rect(20, 16, 900, 30), _status, st);
        }

        static float MemMiB()
        {
#if UNITY_EDITOR
            return UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576f;   // the game's own memory (the Editor itself isn't counted)
#else
            using var p = System.Diagnostics.Process.GetCurrentProcess(); p.Refresh();
            return p.WorkingSet64 / 1048576f;                                                  // what Task Manager shows for the game
#endif
        }

        IEnumerator Run()
        {
            // keep the player's real save / Continue point safe
            string[] keys = { "LastSignal.Save", "LastSignal.State" };
            var backup = new Dictionary<string, string>();
            foreach (var k in keys) if (PlayerPrefs.HasKey(k)) backup[k] = PlayerPrefs.GetString(k);
            int vs = QualitySettings.vSyncCount, fr = Application.targetFrameRate;
            Running = true;
            try
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                // Advance here so exceptions in the sampler also unwind this finally block.
                var sample = Measure();
                while (sample.MoveNext()) yield return sample.Current;
                yield return SceneManager.LoadSceneAsync("MainMenu");
            }
            finally
            {
                Running = false;
                QualitySettings.vSyncCount = vs;
                Application.targetFrameRate = fr;
                QuestState.ResetAll();
                foreach (var k in keys)
                {
                    if (backup.TryGetValue(k, out var value)) PlayerPrefs.SetString(k, value);
                    else PlayerPrefs.DeleteKey(k);
                }
                PlayerPrefs.Save();
            }
            yield return new WaitForSecondsRealtime(8f);
            if (!Running) _status = "";
        }

        IEnumerator Measure()
        {
            var rep = new Report
            {
#if UNITY_EDITOR
                mode = "Unity Editor (Play mode)", ramKind = "Unity memory",
#else
                mode = "Windows build", ramKind = "Process memory",
#endif
                gpu = SystemInfo.graphicsDeviceName, cpu = SystemInfo.processorType, cpuCores = SystemInfo.processorCount,
                api = SystemInfo.graphicsDeviceVersion, ramMB = SystemInfo.systemMemorySize, vramMB = SystemInfo.graphicsMemorySize,
                resolution = Screen.width + "x" + Screen.height, date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"), unity = Application.unityVersion
            };
            float peak = 0f;

            var plan = new (string label, string scene, bool night)[]
            {
                ("Main menu", "MainMenu", false), ("Beach", "Beach", false), ("Jungle", "Jungle", false),
                ("Army Camp", "ArmyCamp", false), ("Tower Site", "TowerSite", false), ("Camp at night", "ArmyCamp", true)
            };
            for (int n = 0; n < plan.Length; n++)
            {
                var (label, scene, night) = plan[n];
                var row = new Row { scene = label };
                _status = $"BENCHMARK {n + 1}/{plan.Length}  {label}: loading";
                if (n > 0 || SceneManager.GetActiveScene().name != scene)
                {
                    QuestState.TowerActivated = night;
                    if (night) QuestState.Escaped = false;
                    float t0 = Time.realtimeSinceStartup;
                    var op = SceneManager.LoadSceneAsync(scene);
                    while (!op.isDone) yield return null;
                    row.loadS = Time.realtimeSinceStartup - t0;
                    // control: until the player can move (includes any arrival cinematic)
                    yield return null;
                    var fpc = FindAnyObjectByType<FirstPersonController>();
                    if (fpc != null)
                    {
                        float c0 = Time.realtimeSinceStartup;
                        while (fpc != null && !fpc.enabled && Time.realtimeSinceStartup - c0 < 90f) yield return null;
                        row.controlS = Time.realtimeSinceStartup - t0;
                    }
                }
                var sampleScene = SceneManager.GetActiveScene();
                _status = $"BENCHMARK {n + 1}/{plan.Length}  {label}: measuring";
                yield return new WaitForSecondsRealtime(1f);                                   // let it settle
                _status = "";
                var times = new List<float>(4096); float ram = 0f; int ramN = 0, frames = 0; float nextRam = 0f;
                var stats = FindAnyObjectByType<PlayerStats>();
                for (float t = 0f; t < SampleSeconds; )
                {
                    yield return null;
                    if (SceneManager.GetActiveScene() != sampleScene || sampleScene.name != scene ||
                        (n > 0 && (stats == null || stats.IsDead)))
                    {
                        Debug.LogError($"Invalid benchmark sample in {label}: player lost or scene changed");
                        yield break;
                    }
                    float dt = Time.unscaledDeltaTime; t += dt; times.Add(dt * 1000f); frames++;
                    if (stats != null && !stats.IsDead) stats.Heal(1000f);                     // nothing can end the run early
                    if (t >= nextRam) { float m = MemMiB(); ram += m; ramN++; peak = Mathf.Max(peak, m); nextRam = t + 0.5f; }
                }
                times.Sort();
                float sum = 0f; foreach (var x in times) sum += x;
                row.frames = frames;
                row.avgFps = frames / (sum / 1000f);
                row.p95Ms = times[Mathf.Clamp(Mathf.CeilToInt(times.Count * 0.95f) - 1, 0, times.Count - 1)];
                row.avgRamMiB = ramN > 0 ? ram / ramN : 0f;
                rep.rows.Add(row);
                Debug.Log($"[Benchmark] {label}: {row.avgFps:0.0} fps, p95 {row.p95Ms:0.00} ms, {row.avgRamMiB:0} MiB, load {row.loadS:0.000} s, control {row.controlS:0.00} s");
            }
            rep.peakRamMiB = peak;

            try
            {
                string json = JsonUtility.ToJson(rep, true);
#if UNITY_EDITOR
                const string folder = "Logs";
#else
                const string folder = "";
#endif
                string path;
                try
                {
                    path = WriteReport(System.IO.Path.Combine(Application.dataPath, "..", folder), json);
                }
                catch (System.Exception first)
                {
                    Debug.LogWarning("[Benchmark] Using fallback directory: " + first.Message);
                    path = WriteReport(Application.persistentDataPath, json);
                }
                _status = "BENCHMARK DONE - saved " + path;
                Debug.Log("[Benchmark] saved " + path + "\n" + json);
            }
            catch (System.Exception error)
            {
                _status = "Benchmark finished, but the report could not be saved.";
                Debug.LogError("[Benchmark] " + error);
            }
        }

        static string WriteReport(string directory, string json)
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(directory, "LastSignal_bench.json"));
            System.IO.Directory.CreateDirectory(directory);
            System.IO.File.WriteAllText(path, json);
            return path;
        }
    }
}
