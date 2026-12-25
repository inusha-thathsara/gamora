using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// Remembers where the player got to, so the main menu can show THAT place and offer CONTINUE.
    /// - When a story scene starts, the team's QuestState (torch, fuel, fuse...), the carried items and the found map
    ///   are written to PlayerPrefs (it only reads QuestState; it writes it back only when you press Continue).
    /// - A few seconds after the player gets control (and every minute) a clean picture of the view - without any UI - is
    ///   saved, and the main menu uses it as its background.
    /// </summary>
    public class GameSave : MonoBehaviour
    {
        const string Key = "LastSignal.Save";
        public static string ShotPath(string scene) => System.IO.Path.Combine(Application.persistentDataPath, "lastsignal_menu_" + scene + (scene == "Beach" && BeachRealismSet.Load() != null ? "_realistic" : "") + ".png");   // the new beach gets its own picture
        static readonly string[] Story = { "Beach", "Jungle", "ArmyCamp", "TowerSite" };

        public static bool HasSave => PlayerPrefs.HasKey(Key) && !string.IsNullOrEmpty(SavedScene);
        public static string SavedScene { get { var s = PlayerPrefs.GetString(Key, ""); int i = s.IndexOf('|'); return i > 0 ? s.Substring(0, i) : ""; } }

        public static void Clear() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); ResumeState.Clear(); }

        /// <summary>Called by MadushaWorldFlow when a story scene starts.</summary>
        public static void OnSceneStarted(string scene, IEnumerable<string> visited)
        {
            if (System.Array.IndexOf(Story, scene) < 0 || Benchmark.Running) return;
            if (QuestState.Escaped) { Clear(); return; }                        // finished: nothing to continue
            var sb = new StringBuilder(scene).Append('|');
            foreach (var f in QuestFields()) if (f.FieldType == typeof(bool)) sb.Append(f.Name).Append('=').Append((bool)f.GetValue(null) ? 1 : 0).Append(';');
            sb.Append('|');
            foreach (var kv in QuestState.SavedInventoryCounts) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
            sb.Append('|').Append(IslandMap.Owned ? 1 : 0).Append('|').Append(string.Join(",", visited));
            if (scene == "Beach")
            {
                // New Game clears this record. Older checkpoints have only five fields.
                var prior = PlayerPrefs.GetString(Key, "").Split('|');
                string saved = prior.Length > 5 && prior[0] == scene ? prior[5] : null;
                sb.Append('|').Append(LootContainer.SelectBeachSupply(saved));
            }
            PlayerPrefs.SetString(Key, sb.ToString()); PlayerPrefs.Save();
            new GameObject("MadushaMenuShot").AddComponent<GameSave>();
        }

        /// <summary>Puts QuestState etc. back the way they were and loads the saved scene.</summary>
        public static void Continue(System.Action<IEnumerable<string>> restoreVisited)
        {
            var parts = PlayerPrefs.GetString(Key, "").Split('|');
            if (parts.Length < 5) { SceneManager.LoadScene("Beach"); return; }
            var fields = new Dictionary<string, FieldInfo>(); foreach (var f in QuestFields()) fields[f.Name] = f;
            foreach (var kv in parts[1].Split(';'))
            {
                var p = kv.Split('='); if (p.Length != 2 || !fields.TryGetValue(p[0], out var f) || f.FieldType != typeof(bool)) continue;
                f.SetValue(null, p[1] == "1");
            }
            QuestState.SavedInventoryCounts.Clear();
            foreach (var kv in parts[2].Split(';'))
            {
                var p = kv.Split('='); if (p.Length == 2 && int.TryParse(p[1], out var n)) QuestState.SavedInventoryCounts[p[0]] = n;
            }
            QuestState.HasSavedInventory = QuestState.SavedInventoryCounts.Count > 0 || QuestState.HasSavedInventory;
            IslandMap.Owned = parts[3] == "1";
            restoreVisited?.Invoke(parts[4].Split(','));
            ResumeState.Prepare(parts[0]);                                     // exact spot, stats, bag, progress
            SceneManager.LoadScene(parts[0]);
        }

        static IEnumerable<FieldInfo> QuestFields() => typeof(QuestState).GetFields(BindingFlags.Public | BindingFlags.Static);

        // ---------- the menu picture ----------
        IEnumerator Start()
        {
            var fpc = FindAnyObjectByType<FirstPersonController>();
            while (fpc != null && !fpc.enabled) yield return null;               // after the arrival cutscene
            yield return new WaitForSeconds(4f);
            Capture();                                                           // once per area: the first good look at it
        }

        public static void CaptureNow() => Capture();
        static string Area => SceneManager.GetActiveScene().name;

        static void Capture()
        {
            if (Benchmark.Running) return;
            var cam = Camera.main;
            if (cam == null || !cam.isActiveAndEnabled) return;
            if (System.Array.IndexOf(Story, Area) < 0 || System.IO.File.Exists(ShotPath(Area))) return;   // one fixed picture per area
            const int W = 1280, H = 720;
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            var ct = cam.transform; var p0 = ct.position; var r0 = ct.rotation; float fov0 = cam.fieldOfView;
            try
            {
                // a wider, higher look at the place - not the floor in front of your feet
                var fwd = ct.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
                float up = Physics.Raycast(p0, Vector3.up, out var hu, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, hu.distance - 0.4f) : 2.2f;
                var lifted = p0 + Vector3.up * Mathf.Min(up, 2.2f);
                float back = Physics.Raycast(lifted, -fwd, out var hb, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, hb.distance - 0.5f) : 3f;
                ct.SetPositionAndRotation(lifted - fwd * Mathf.Min(back, 3f), Quaternion.LookRotation(Quaternion.AngleAxis(8f, Vector3.Cross(Vector3.up, fwd)) * fwd));
                cam.fieldOfView = 62f;
                cam.targetTexture = rt; cam.Render();                            // the 3D view only - overlay UI is not in it
                var old = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = old;
                System.IO.File.WriteAllBytes(ShotPath(Area), tex.EncodeToPNG());
                Destroy(tex);
            }
            catch (System.Exception e) { Debug.LogWarning("[Madusha] menu picture not saved: " + e.Message); }
            finally { cam.targetTexture = prev; ct.SetPositionAndRotation(p0, r0); cam.fieldOfView = fov0; RenderTexture.ReleaseTemporary(rt); }
        }

        public static Texture2D LoadShot(string scene)
        {
            try
            {
                var path = ShotPath(scene);
                if (!System.IO.File.Exists(path)) return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                return tex.LoadImage(System.IO.File.ReadAllBytes(path)) ? tex : null;
            }
            catch { return null; }
        }
    }
}
