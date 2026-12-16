using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// The survivor's map. It lies in the cave (next to the crystal lock). Once it has been picked up,
    /// [M] opens it in every scene: the whole island, the route, and a pulsing "YOU ARE HERE" marker on the
    /// place the player is in right now (it moves a little as you walk around), plus where to go next.
    /// </summary>
    public class IslandMap : MonoBehaviour
    {
        public static bool Owned;
        public static IslandMap I { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Owned = false; I = null; }

        GameObject _ui; CanvasGroup _group; Image _you; TextMeshProUGUI _youLabel; RectTransform _sheet;
        FirstPersonController _fpc; bool _fpcWasEnabled; Vector3 _origin; float _openedAt;

        public bool IsOpen => _ui != null && _ui.activeSelf;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _origin = _fpc != null ? _fpc.transform.position : Vector3.zero;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (IsOpen)
            {
                Pulse();
                if ((kb.mKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) && Time.unscaledTime - _openedAt > 0.2f) { if (kb.escapeKey.wasPressedThisFrame) StoryFX.SwallowEscape(); Close(); }
                return;
            }
            if (!Owned || !kb.mKey.wasPressedThisFrame) return;
            if (_fpc == null || !_fpc.enabled || Time.timeScale <= 0f) return;                 // cutscene / pause
            if (MadushaScreenFX.Exists && MadushaScreenFX.I.NoteOpen) return;
            Open(false);
        }

        // ---------------- open / close ----------------
        public void Open(bool justFound)
        {
            if (_ui == null) Build();
            Refresh();
            _ui.SetActive(true); _openedAt = Time.unscaledTime;
            if (_fpc != null) { _fpcWasEnabled = _fpc.enabled; _fpc.enabled = false; }
            AudioLibrary.Play2D("UI/ui_button_click", 0.4f);
            StartCoroutine(FadeIn(justFound));
        }

        public void Close()
        {
            if (_ui == null) return;
            _ui.SetActive(false);
            if (_fpc != null && _fpcWasEnabled) _fpc.enabled = true;
        }

        IEnumerator FadeIn(bool justFound)
        {
            _group.alpha = 0f;
            _sheet.localScale = Vector3.one * (justFound ? 0.6f : 0.94f);
            _sheet.localRotation = Quaternion.Euler(0f, 0f, justFound ? -8f : 0f);
            float dur = justFound ? 0.9f : 0.25f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                _group.alpha = k;
                _sheet.localScale = Vector3.one * Mathf.Lerp(justFound ? 0.6f : 0.94f, 1f, k);
                _sheet.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(justFound ? -8f : 0f, 0f, k));
                yield return null;
            }
            _group.alpha = 1f; _sheet.localScale = Vector3.one; _sheet.localRotation = Quaternion.identity;
        }

        // ---------------- where am I ----------------
        static string CurrentPlace()
        {
            string s = SceneManager.GetActiveScene().name;
            if (s == "Jungle" && JungleAmbience.I != null && JungleAmbience.I.InCave) return "Cave";
            return JourneyMap.Knows(s) ? s : "Beach";
        }

        static string NextPlace(string here)
        {
            if (here == "ArmyCamp" && QuestState.TowerActivated) return null;          // done: wait for the rescue
            int i = System.Array.IndexOf(JourneyMap.Route, here);
            return i >= 0 && i + 1 < JourneyMap.Route.Length ? JourneyMap.Route[i + 1] : null;
        }

        void Refresh()
        {
            string here = CurrentPlace();
            var p = JourneyMap.Places[here];
            // walking around the area moves the marker a little (the map is not to scale)
            if (_fpc != null)
            {
                var d = _fpc.transform.position - _origin;
                p += new Vector2(Mathf.Clamp(d.x / 900f, -0.035f, 0.035f), Mathf.Clamp(d.z / 900f, -0.035f, 0.035f));
            }
            var r = _you.rectTransform; r.anchorMin = r.anchorMax = p;
            var lr = _youLabel.rectTransform; lr.anchorMin = p + new Vector2(-0.22f, -0.085f); lr.anchorMax = p + new Vector2(0.22f, -0.03f);
            string next = NextPlace(here);
            _footer.text = MadushaUI.Keys($"You are in <b>{JourneyMap.Names[here]}</b>" +
                           (next != null ? $"      Next:  <b>{JourneyMap.Names[next]}</b>" : "      Signal the rescue helicopter") + "      [M] Close");
        }
        TextMeshProUGUI _footer;

        void Pulse()
        {
            float s = 30f + Mathf.Sin(Time.unscaledTime * 6f) * 7f;
            _you.rectTransform.sizeDelta = new Vector2(s, s);
            _youLabel.alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
        }

        // ---------------- UI ----------------
        void Build()
        {
            var canvas = MadushaUI.MakeCanvas(transform, "IslandMap", 528);
            _ui = canvas.gameObject;
            _group = _ui.AddComponent<CanvasGroup>(); _group.blocksRaycasts = false;
            var root = canvas.transform;
            var bg = new GameObject("Dim", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(root, false);
            MadushaUI.Rect(bg, Vector2.zero, Vector2.one); bg.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);

            var sheet = new GameObject("Sheet", typeof(RectTransform), typeof(Image)); sheet.transform.SetParent(root, false);
            _sheet = MadushaUI.Rect(sheet, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f)); _sheet.sizeDelta = new Vector2(820f, 820f);
            var si = sheet.GetComponent<Image>(); si.sprite = JourneyMap.Island(); si.raycastTarget = false; si.preserveAspect = true;
            var fitter = _ui.AddComponent<MapFit>(); fitter.sheet = _sheet;
            var ink = new Color(0.3f, 0.2f, 0.12f);
            MadushaUI.Text(sheet.transform, new Vector2(0f, 0.92f), new Vector2(1f, 0.99f), 28, ink, FontStyles.Bold | FontStyles.SmallCaps, shadow: false).text = "Survivor's map";

            // the route + every place
            var route = JourneyMap.Route;
            for (int i = 1; i < route.Length; i++) JourneyMap.Dots(sheet.transform, JourneyMap.Places[route[i - 1]], JourneyMap.Places[route[i]], new Color(ink.r, ink.g, ink.b, 0.55f), 0.55f);
            foreach (var kv in JourneyMap.Places)
            {
                JourneyMap.Marker(sheet.transform, kv.Value, new Color(ink.r, ink.g, ink.b, 0.8f), 16f);
                var t = MadushaUI.Text(sheet.transform, kv.Value + new Vector2(-0.2f, 0.018f), kv.Value + new Vector2(0.2f, 0.06f), 20, ink, FontStyles.Bold, shadow: false);
                t.characterSpacing = 4f; t.text = JourneyMap.Names[kv.Key];
            }
            var red = new Color(0.65f, 0.08f, 0.05f, 1f);
            _you = JourneyMap.Marker(sheet.transform, JourneyMap.Places["Beach"], red, 30f);
            _youLabel = MadushaUI.Text(sheet.transform, Vector2.zero, Vector2.one, 22, red, FontStyles.Bold, shadow: false);
            _youLabel.characterSpacing = 6f; _youLabel.text = "YOU ARE HERE";

            MadushaUI.Band(root, new Vector2(0.1f, 0.03f), new Vector2(0.9f, 0.09f), new Color(0f, 0f, 0f, 0.6f));
            _footer = MadushaUI.Text(root, new Vector2(0.1f, 0.035f), new Vector2(0.9f, 0.085f), 22, MadushaUI.Cream);
            _ui.SetActive(false);
        }

        /// <summary>Keeps the map square and on screen at any resolution.</summary>
        class MapFit : MonoBehaviour
        {
            public RectTransform sheet;
            void LateUpdate()
            {
                var c = GetComponent<Canvas>(); if (c == null || sheet == null) return;
                var size = ((RectTransform)c.transform).rect.size;
                float s = Mathf.Min(size.x * 0.8f, size.y * 0.78f);
                sheet.sizeDelta = new Vector2(s, s);
            }
        }

        // ---------------- the map in the cave ----------------
        public static void PlaceMapInCave()
        {
            if (Owned) return;
            Transform anchor = null;
            var lockObj = FindAnyObjectByType<SymbolLock>();
            if (lockObj != null) anchor = lockObj.transform;
            if (anchor == null) { var door = FindAnyObjectByType<CrystalDoor>(); if (door != null) anchor = door.transform; }
            if (anchor == null) return;
            var player = FindAnyObjectByType<FirstPersonController>();
            Vector3 spot = Vector3.zero; bool found = false;
            // try spots around the lock, preferring the side the player comes from
            var dirs = new List<Vector3> { anchor.forward, -anchor.forward, anchor.right, -anchor.right };
            if (player != null) { var toP = player.transform.position - anchor.position; toP.y = 0f; if (toP.sqrMagnitude > 0.1f) dirs.Insert(0, toP.normalized); }
            foreach (var d in dirs)
                foreach (var dist in new[] { 1.8f, 2.6f, 1.3f })
                {
                    var p = anchor.position + new Vector3(d.x, 0f, d.z).normalized * dist + Vector3.up * 1.2f;
                    if (Physics.CheckSphere(p, 0.25f, ~0, QueryTriggerInteraction.Ignore)) continue;               // inside a wall
                    if (!Physics.Raycast(p, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore) || g.normal.y < 0.7f) continue;
                    if (Physics.Linecast(anchor.position + Vector3.up * 1.2f, p, ~0, QueryTriggerInteraction.Ignore)) continue;  // other side of the rock
                    spot = g.point; found = true; break;
                }
            if (!found) return;
            var go = new GameObject("SurvivorMap");
            go.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.AddComponent<IslandMapPickup>();
        }
    }

    /// <summary>[E] Pick up the survivor's map (a weathered paper on the cave floor, with a soft glow so it can be found).</summary>
    public class IslandMapPickup : MonoBehaviour, IInteractable
    {
        bool _taken; Light _glow;
        public string PromptText => _taken ? string.Empty : "Pick up the old map";

        void Start()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube); paper.name = "Paper";
            paper.transform.SetParent(transform, false);
            paper.transform.localPosition = new Vector3(0f, 0.012f, 0f); paper.transform.localScale = new Vector3(0.55f, 0.01f, 0.4f);
            if (shader != null)
            {
                var m = new Material(shader);
                m.SetTexture("_BaseMap", JourneyMap.Island().texture); m.SetColor("_BaseColor", new Color(0.95f, 0.9f, 0.8f)); m.SetFloat("_Smoothness", 0.1f);
                paper.GetComponent<Renderer>().sharedMaterial = m;
                foreach (var side in new[] { -1f, 1f })
                {
                    var roll = GameObject.CreatePrimitive(PrimitiveType.Cylinder); roll.name = "Roll";
                    Object.Destroy(roll.GetComponent<Collider>());
                    roll.transform.SetParent(transform, false);
                    roll.transform.localPosition = new Vector3(side * 0.29f, 0.035f, 0f); roll.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    roll.transform.localScale = new Vector3(0.06f, 0.2f, 0.06f);
                    var rm = new Material(shader); rm.SetColor("_BaseColor", new Color(0.72f, 0.62f, 0.45f)); roll.GetComponent<Renderer>().sharedMaterial = rm;
                }
            }
            var col = paper.GetComponent<BoxCollider>(); col.size = new Vector3(1.4f, 30f, 1.6f); col.isTrigger = false;   // easy to aim at
            var lg = new GameObject("Glow"); lg.transform.SetParent(transform, false); lg.transform.localPosition = Vector3.up * 0.6f;
            _glow = lg.AddComponent<Light>(); _glow.type = LightType.Point; _glow.color = new Color(1f, 0.78f, 0.45f); _glow.range = 3f; _glow.intensity = 1.2f; _glow.shadows = LightShadows.None;
        }

        void Update() { if (_glow != null) _glow.intensity = 1f + 0.4f * Mathf.Sin(Time.time * 2.2f); }

        public void Interact(GameObject interactor)
        {
            if (_taken || (MadushaScreenFX.Exists && MadushaScreenFX.I.NoteBlocksInteract)) return;
            _taken = true;
            IslandMap.Owned = true;
            JungleAmbience.I?.PlayPickup();
            MadushaScreenFX.I.Message(MadushaUI.Keys("You found an old map of the island.   [M] Map"), 3.5f);
            if (IslandMap.I != null) IslandMap.I.Open(true);
            Destroy(gameObject);
        }
    }
}
