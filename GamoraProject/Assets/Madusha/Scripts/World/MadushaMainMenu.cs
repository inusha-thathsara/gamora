using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Gamora.Core;

namespace Gamora.Madusha
{
    /// <summary>
    /// Cinematic "LAST SIGNAL" title screen, laid over the team's MainMenu scene at runtime (their scene and MainMenuUI
    /// are not changed: their menu canvas is only hidden, and New Game / Quit call their own MainMenuUI methods).
    /// Fade in from black, letterbox, flickering radio-signal title, live signal waveform, faint SOS morse in the static,
    /// text menu that works with the mouse and with W/S/arrows + Enter.
    /// </summary>
    public class MadushaMainMenu : MonoBehaviour
    {
        class Item { public string label; public System.Action action; public TextMeshProUGUI text; public RectTransform rect; public Image dash; }

        readonly List<Item> _items = new();
        readonly List<Canvas> _hidden = new();
        readonly List<RectTransform> _bars = new();
        int _sel; bool _busy; float _flickerAt; RectTransform _drift;
        Canvas _canvas; CanvasGroup _menuGroup, _controlsGroup; Image _black; TextMeshProUGUI _title, _titleGhost;
        AudioSource _static, _morse, _music, _rainSnd;
        RawImage _bg, _rain1, _rain2, _bolt, _flash, _grain, _beacon, _beam; RectTransform _boltR, _beamR; float _nextBolt;
        Gamora.UI.MainMenuUI _team;

        Canvas _cover;
        void Awake()
        {
            // black from the very first frame, so the team's menu scene behind never flashes up before ours is built
            _cover = MadushaUI.MakeCanvas(transform, "MenuCover", 999);
            var b = new GameObject("Black", typeof(RectTransform), typeof(Image)); b.transform.SetParent(_cover.transform, false);
            MadushaUI.Rect(b, Vector2.zero, Vector2.one); var im = b.GetComponent<Image>(); im.color = Color.black; im.raycastTarget = false;
        }

        IEnumerator Start()
        {
            yield return null;                                                        // after the team's MainMenuUI.Start
            _team = FindAnyObjectByType<Gamora.UI.MainMenuUI>();
            foreach (var c in FindObjectsByType<Canvas>())
                if (c.isRootCanvas && c.enabled && c.GetComponent<MadushaCanvasTag>() == null) { c.enabled = false; _hidden.Add(c); }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Build();
            if (_cover != null) Destroy(_cover.gameObject);                 // our own black fade takes over from here
            _static = Loop(StaticClip(), 0.05f);
            _morse = Loop(MorseClip(), 0.07f);
            var storm = AudioLibrary.Load("Ambient/amb_storm_rain_heavy"); if (storm != null) _rainSnd = Loop(storm, 0.28f);
            // your own menu track: drop an mp3 at Assets/Madusha/Resources/MadushaSfx/menu_music.mp3
            var music = StoryFX.Sfx("menu_music"); if (music != null) { _music = Loop(music, 0f); StartCoroutine(FadeMusic()); }
            _flickerAt = Time.time + 3f;

            // fade in: black -> title -> menu
            _title.maxVisibleCharacters = 0;
            for (float t = 0; t < 2.8f; t += Time.unscaledDeltaTime)
            {
                _black.color = new Color(0, 0, 0, 1f - t / 2.8f);
                _title.alpha = 1f;
                int n = Mathf.Clamp(Mathf.FloorToInt((t - 0.8f) / 0.11f), 0, _title.text.Length);
                _title.maxVisibleCharacters = n;
                yield return null;
            }
            _title.maxVisibleCharacters = 99999;
            _black.color = new Color(0, 0, 0, 0); _title.alpha = 1f;
            for (float t = 0; t < 0.8f; t += Time.unscaledDeltaTime) { _menuGroup.alpha = t / 0.8f; yield return null; }
            _menuGroup.alpha = 1f;
        }

        void OnDestroy() { foreach (var c in _hidden) if (c != null) c.enabled = true; }

        // ---------------- input ----------------
        void Update()
        {
            AnimateSignal();
            if (_busy || Benchmark.Running || _menuGroup == null) return;
            var kb = Keyboard.current; var mouse = Mouse.current;

            if (_controlsGroup.alpha > 0.5f)
            {
                if ((kb != null && (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame)) StartCoroutine(ShowControls(false));
                return;
            }
            if (_menuGroup.alpha < 0.5f) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (kb != null && kb.f8Key.wasPressedThisFrame && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
            {
                Benchmark.StartFromMenu();
                return;
            }
#endif
            int prev = _sel;
            if (kb != null)
            {
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) _sel = (_sel + 1) % _items.Count;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) _sel = (_sel + _items.Count - 1) % _items.Count;
            }
            bool click = false;
            if (mouse != null)
            {
                var pos = mouse.position.ReadValue();
                for (int i = 0; i < _items.Count; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(_items[i].rect, pos, null))
                    {
                        if (mouse.delta.ReadValue().sqrMagnitude > 0.01f) _sel = i;
                        if (mouse.leftButton.wasPressedThisFrame) { _sel = i; click = true; }
                    }
            }
            if (prev != _sel) AudioLibrary.Play2D("UI/ui_button_click", 0.18f, 1.4f, 1.5f);
            if (click || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)))
            {
                AudioLibrary.Play2D("UI/ui_button_click", 0.6f);
                _items[_sel].action();
            }
            for (int i = 0; i < _items.Count; i++)
            {
                bool on = i == _sel; var it = _items[i];
                it.text.color = Color.Lerp(it.text.color, on ? MadushaUI.Gold : new Color(0.86f, 0.84f, 0.78f, 0.75f), Time.unscaledDeltaTime * 12f);
                var p = it.text.rectTransform.anchoredPosition; p.x = Mathf.Lerp(p.x, on ? 26f : 0f, Time.unscaledDeltaTime * 12f); it.text.rectTransform.anchoredPosition = p;
                var dc = it.dash.color; dc.a = Mathf.Lerp(dc.a, on ? 1f : 0f, Time.unscaledDeltaTime * 12f); it.dash.color = dc;
            }
        }

        // ---------------- actions ----------------
        void NewGame() { if (!_busy) { GameSave.Clear(); MadushaWorldFlow.ForgetVisited(); TorchBattery.ResetCarry(); MadushaJournal.Clear(); ObjectiveGuide.ResetHidden(); StartCoroutine(Leave(true)); } }
        void ContinueGame() { if (!_busy) { _continue = true; StartCoroutine(Leave(true)); } }
        bool _continue;
        void Quit() { if (!_busy) StartCoroutine(Leave(false)); }

        IEnumerator Leave(bool play)
        {
            _busy = true;
            if (play) AudioLibrary.Play2D("Storm/sfx_thunder_crack_02", 0.5f, 0.7f, 0.75f);
            for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime)
            {
                float k = t / 1.4f;
                _black.color = new Color(0, 0, 0, k);
                if (_static) _static.volume = 0.05f * (1f - k); if (_morse) _morse.volume = 0.07f * (1f - k);
                if (_music) _music.volume = 0.6f * (1f - k); if (_rainSnd) _rainSnd.volume = 0.28f * (1f - k);
                AudioListener.volume = Mathf.Lerp(1f, 0.15f, k);
                yield return null;
            }
            AudioListener.volume = 1f;
            if (play && _continue) { GameSave.Continue(MadushaWorldFlow.RestoreVisited); yield break; }
            IslandMap.Owned = false;
            if (play)
            {
                if (_team != null) _team.OnPlayClicked();
                else { QuestState.ResetAll(); SceneManager.LoadScene("Beach"); }
            }
            else
            {
                if (_team != null) _team.OnQuitClicked();
                else Application.Quit();
                _busy = false; _black.color = new Color(0, 0, 0, 0);
            }
        }

        IEnumerator ShowControls(bool show)
        {
            _busy = true;
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.3f; _controlsGroup.alpha = show ? k : 1f - k; _menuGroup.alpha = show ? 1f - k : k;
                yield return null;
            }
            _controlsGroup.alpha = show ? 1f : 0f; _menuGroup.alpha = show ? 0f : 1f;
            _busy = false;
        }

        // ---------------- look ----------------
        void AnimateSignal()
        {
            float t = Time.unscaledTime;
            AnimateWorld(t);
            if (_drift != null)                                                    // slow Ken Burns drift over the picture
            {
                float k = Mathf.Sin(t * 0.05f);
                _drift.localScale = Vector3.one * (1.04f + 0.03f * Mathf.Sin(t * 0.07f));
                _drift.anchoredPosition = new Vector2(k * 25f, Mathf.Cos(t * 0.04f) * 12f);
            }
            for (int i = 0; i < _bars.Count; i++)
            {
                float x = i / (float)_bars.Count;
                float burst = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 0.9f)), 6f);                      // every few seconds the signal "breaks through"
                float h = 3f + 26f * Mathf.Abs(Mathf.Sin(x * 22f + t * 5f) * Mathf.Sin(x * 7f - t * 2.3f)) * (0.35f + burst) * (1f - Mathf.Abs(x - 0.5f) * 1.6f)
                          + Mathf.PerlinNoise(i * 0.7f, t * 6f) * 6f;
                _bars[i].sizeDelta = new Vector2(_bars[i].sizeDelta.x, h);
            }
            if (_title == null) return;
            // the title flickers like a weak radio signal now and then
            if (Time.time > _flickerAt)
            {
                _flickerAt = Time.time + Random.Range(3.5f, 7f);
                StartCoroutine(Flicker());
            }
        }

        IEnumerator Flicker()
        {
            for (int i = 0; i < 5; i++)
            {
                _title.alpha = Random.Range(0.25f, 0.8f);
                _titleGhost.alpha = Random.Range(0.2f, 0.5f);
                _titleGhost.rectTransform.anchoredPosition = new Vector2(Random.Range(-14f, 14f), Random.Range(-3f, 3f));
                yield return new WaitForSecondsRealtime(Random.Range(0.03f, 0.08f));
            }
            _title.alpha = 1f; _titleGhost.alpha = 0f;
        }

        // ---------------- the living key art ----------------
        void BuildLife(Transform bg)
        {
            // the tower's red beacon, blinking (sits on the mast top in the painting)
            var b = new GameObject("Beacon", typeof(RectTransform), typeof(RawImage)); b.transform.SetParent(bg, false);
            var br = (RectTransform)b.transform; br.anchorMin = br.anchorMax = new Vector2(0.902f, 0.8677f); br.sizeDelta = new Vector2(70f, 70f);
            _beacon = b.GetComponent<RawImage>(); _beacon.texture = SunRays.GlowTexture(); _beacon.color = new Color(1f, 0.1f, 0.05f, 0f); _beacon.raycastTarget = false;
            // a rescue helicopter far off over the sea, its searchlight sweeping the water
            var beam = new GameObject("Searchlight", typeof(RectTransform), typeof(RawImage)); beam.transform.SetParent(bg, false);
            _beamR = (RectTransform)beam.transform; _beamR.anchorMin = _beamR.anchorMax = new Vector2(0.34f, 0.8f); _beamR.pivot = new Vector2(0.5f, 1f); _beamR.sizeDelta = new Vector2(150f, 620f);
            _beam = beam.GetComponent<RawImage>(); _beam.texture = BeamTexture(); _beam.color = new Color(0.85f, 0.9f, 1f, 0.16f); _beam.raycastTarget = false;
        }

        void AnimateWorld(float t)
        {
            if (_beacon != null) { float ph = Mathf.Repeat(t, 1.6f); _beacon.color = new Color(1f, 0.1f, 0.05f, ph < 0.35f ? Mathf.Sin(ph / 0.35f * Mathf.PI) * 0.95f : 0f); }
            if (_beamR != null)
            {
                _beamR.anchorMin = _beamR.anchorMax = new Vector2(0.34f + Mathf.Sin(t * 0.05f) * 0.06f, 0.8f + Mathf.Sin(t * 0.13f) * 0.01f);
                _beamR.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.35f) * 24f);
                _beam.color = new Color(0.85f, 0.9f, 1f, 0.12f + Mathf.PerlinNoise(t * 0.8f, 1f) * 0.08f);
            }
            if (_rain1 != null) _rain1.uvRect = new Rect(t * 0.18f, t * 1.6f, 2.2f, 1.3f);
            if (_rain2 != null) _rain2.uvRect = new Rect(t * 0.3f + 0.37f, t * 2.6f, 1.2f, 0.75f);
            if (_grain != null) _grain.uvRect = new Rect(Random.value, Random.value, 3f, 1.7f);
            if (_flash != null && t > _nextBolt) { _nextBolt = t + Random.Range(7f, 14f); StartCoroutine(Lightning()); }
        }

        IEnumerator Lightning()
        {
            var tex = Resources.Load<Texture2D>(MadushaWorldFlow.Folder + "MenuBolt" + Random.Range(1, 4));
            if (tex != null) { _bolt.texture = tex; _boltR.anchorMin = _boltR.anchorMax = new Vector2(Random.Range(0.45f, 0.95f), 1f); _boltR.sizeDelta = new Vector2(Random.Range(220f, 340f), Random.Range(480f, 680f)); _boltR.localScale = new Vector3(Random.value < 0.5f ? -1f : 1f, 1f, 1f); }
            float[] pulses = { 1f, 0.3f, 0.85f, 0f };
            foreach (var p in pulses)
            {
                _flash.color = new Color(0.75f, 0.82f, 1f, 0.32f * p); _bolt.color = new Color(1f, 1f, 1f, p);
                if (_bg != null) _bg.color = Color.Lerp(Color.white, new Color(1.6f, 1.7f, 2f), p * 0.5f);
                yield return new WaitForSecondsRealtime(Random.Range(0.04f, 0.09f));
            }
            for (float k = 1f; k > 0f; k -= Time.unscaledDeltaTime * 3f) { _flash.color = new Color(0.75f, 0.82f, 1f, 0.12f * k); _bolt.color = new Color(1f, 1f, 1f, 0f); if (_bg != null) _bg.color = Color.white; yield return null; }
            _flash.color = new Color(0.75f, 0.82f, 1f, 0f);
            yield return new WaitForSecondsRealtime(Random.Range(0.5f, 1.6f));                     // the sound arrives later
            if (!_busy) AudioLibrary.Play2D(Random.value < 0.5f ? "Storm/sfx_thunder_crack_01" : "Storm/sfx_thunder_crack_02", Random.Range(0.35f, 0.6f), 0.85f, 1f);
        }

        IEnumerator FadeMusic() { for (float t = 0; t < 4f && _music != null; t += Time.unscaledDeltaTime) { if (!_busy) _music.volume = Mathf.Lerp(0f, 0.6f, t / 4f); yield return null; } }

        static RawImage Overlay(Transform root, string name, Texture tex, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(root, false);
            MadushaUI.Rect(g, Vector2.zero, Vector2.one);
            var ri = g.GetComponent<RawImage>(); ri.texture = tex; ri.color = c; ri.raycastTarget = false; return ri;
        }

        static Texture2D _grainTex, _vigTex, _beamTex;
        static Texture2D GrainTexture()
        {
            if (_grainTex != null) return _grainTex;
            const int n = 256; _grainTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var px = new Color32[n * n]; var r = new System.Random(5);
            for (int i = 0; i < px.Length; i++) { byte v = (byte)r.Next(0, 256); px[i] = new Color32(v, v, v, (byte)r.Next(40, 200)); }
            _grainTex.SetPixels32(px); _grainTex.Apply(); return _grainTex;
        }
        static Texture2D VignetteTexture()
        {
            if (_vigTex != null) return _vigTex;
            const int n = 256; _vigTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = x / (n - 1f) * 2f - 1f, dy = y / (n - 1f) * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy) / 1.34f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0.55f, 1.05f, r) * 255));
            }
            _vigTex.SetPixels32(px); _vigTex.Apply(); return _vigTex;
        }
        static Texture2D BeamTexture()
        {
            if (_beamTex != null) return _beamTex;
            const int w = 64, h = 256; _beamTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float v = y / (h - 1f);                    // 1 at the top (the light), 0 at the far end
                float half = Mathf.Lerp(0.5f, 0.06f, v);   // a cone: narrow at the light, wide at the water
                float ax = Mathf.Abs(x / (w - 1f) - 0.5f);
                float a = Mathf.Clamp01(1f - ax / half) * Mathf.Pow(v, 0.6f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0f, 1f, a) * 255));
            }
            _beamTex.SetPixels32(px); _beamTex.Apply(); return _beamTex;
        }

        void Build()
        {
            _canvas = MadushaUI.MakeCanvas(transform, "LastSignalMenu", 540);
            var root = _canvas.transform;
            // key art: the island at night in the storm, the tower on the summit - slowly drifting
            {
                var art = Resources.Load<Texture2D>(MadushaWorldFlow.Folder + "MenuArt");
                string area = GameSave.HasSave ? GameSave.SavedScene : "";
                var shot = area == "Beach" || area == "Jungle" || area == "ArmyCamp" ? GameSave.LoadShot(area) : null;   // one fixed picture per area
                if (shot != null) art = null;
                Texture tex = shot != null ? shot : (Texture)art;
                if (tex != null)
                {
                    var bg = new GameObject("KeyArt", typeof(RectTransform), typeof(RawImage)); bg.transform.SetParent(root, false);
                    MadushaUI.Rect(bg, new Vector2(-0.05f, -0.05f), new Vector2(1.05f, 1.05f));
                    _bg = bg.GetComponent<RawImage>(); _bg.texture = tex; _bg.raycastTarget = false;
                    _bg.color = shot != null ? new Color(0.78f, 0.8f, 0.88f) : Color.white;      // graded a little cold and dark
                    _drift = (RectTransform)bg.transform;
                    if (art != null) BuildLife(bg.transform);
                }
            }
            // rain over everything, two layers
            _rain1 = Overlay(root, "Rain", Resources.Load<Texture2D>(MadushaWorldFlow.Folder + "MenuRain"), new Color(0.75f, 0.82f, 0.9f, 0.22f));
            _rain2 = Overlay(root, "RainNear", Resources.Load<Texture2D>(MadushaWorldFlow.Folder + "MenuRain"), new Color(0.8f, 0.86f, 0.95f, 0.12f));
            // lightning: a bolt and a flash over the whole frame
            var boltGo = new GameObject("Bolt", typeof(RectTransform), typeof(RawImage)); boltGo.transform.SetParent(root, false);
            _bolt = boltGo.GetComponent<RawImage>(); _bolt.raycastTarget = false; _bolt.color = new Color(1f, 1f, 1f, 0f);
            _boltR = (RectTransform)boltGo.transform; _boltR.anchorMin = _boltR.anchorMax = new Vector2(0.75f, 1f); _boltR.pivot = new Vector2(0.5f, 1f); _boltR.sizeDelta = new Vector2(300f, 600f);
            _flash = Overlay(root, "Flash", null, new Color(0.75f, 0.82f, 1f, 0f));
            _nextBolt = Time.unscaledTime + Random.Range(3f, 6f);
            // reading shade on the left, letterbox bars
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(RawImage)); shade.transform.SetParent(root, false);
            MadushaUI.Rect(shade, Vector2.zero, new Vector2(0.62f, 1f));
            var sh = shade.GetComponent<RawImage>(); sh.texture = Gradient(); sh.color = new Color(0f, 0f, 0f, 0.85f); sh.raycastTarget = false;
            MadushaUI.Line(root, new Vector2(0f, 0.92f), Vector2.one, Color.black);
            MadushaUI.Line(root, Vector2.zero, new Vector2(1f, 0.08f), Color.black);

            // title
            _titleGhost = MadushaUI.Text(root, new Vector2(0.07f, 0.6f), new Vector2(0.7f, 0.78f), 118, new Color(0.85f, 0.2f, 0.12f), FontStyles.Bold, TextAlignmentOptions.Left, shadow: false);
            _titleGhost.characterSpacing = 22f; _titleGhost.text = "LAST SIGNAL"; _titleGhost.alpha = 0f;
            _title = MadushaUI.Text(root, new Vector2(0.07f, 0.6f), new Vector2(0.7f, 0.78f), 118, MadushaUI.Cream, FontStyles.Bold, TextAlignmentOptions.Left);
            _title.characterSpacing = 22f; _title.text = "LAST SIGNAL"; _title.alpha = 0f;
            MadushaUI.Line(root, new Vector2(0.075f, 0.585f), new Vector2(0.36f, 0.588f), new Color(MadushaUI.Gold.r, MadushaUI.Gold.g, MadushaUI.Gold.b, 0.8f));
            var sub = MadushaUI.Text(root, new Vector2(0.075f, 0.54f), new Vector2(0.6f, 0.58f), 22, MadushaUI.Muted, FontStyles.Normal, TextAlignmentOptions.Left);
            sub.characterSpacing = 12f; sub.text = "A GAMORA SURVIVAL STORY";

            // live signal waveform
            var wave = new GameObject("Signal", typeof(RectTransform)); wave.transform.SetParent(root, false);
            var wr = MadushaUI.Rect(wave, new Vector2(0.38f, 0.565f), new Vector2(0.6f, 0.605f));
            for (int i = 0; i < 48; i++)
            {
                var b = new GameObject("Bar", typeof(RectTransform), typeof(Image)); b.transform.SetParent(wave.transform, false);
                var r = (RectTransform)b.transform; r.anchorMin = r.anchorMax = new Vector2(i / 47f, 0.5f); r.sizeDelta = new Vector2(3f, 4f);
                var im = b.GetComponent<Image>(); im.color = new Color(MadushaUI.Gold.r, MadushaUI.Gold.g, MadushaUI.Gold.b, 0.65f); im.raycastTarget = false;
                _bars.Add(r);
            }

            // menu
            var menu = new GameObject("Menu", typeof(RectTransform)); menu.transform.SetParent(root, false);
            MadushaUI.Rect(menu, new Vector2(0.075f, 0.2f), new Vector2(0.45f, 0.46f));
            _menuGroup = menu.AddComponent<CanvasGroup>(); _menuGroup.alpha = 0f; _menuGroup.blocksRaycasts = false;
            int idx = 0;
            if (GameSave.HasSave)
            {
                string place = JourneyMap.Names.TryGetValue(GameSave.SavedScene, out var nm) ? nm : GameSave.SavedScene.ToUpperInvariant();
                AddItem(menu.transform, "CONTINUE", ContinueGame, idx++, place);
            }
            AddItem(menu.transform, "NEW GAME", NewGame, idx++);
            AddItem(menu.transform, "CONTROLS", () => StartCoroutine(ShowControls(true)), idx++);
            AddItem(menu.transform, "FULLSCREEN [F11]", DisplayMode.Toggle, idx++);
            AddItem(menu.transform, "QUIT", Quit, idx++);
            var hint = MadushaUI.Text(menu.transform, new Vector2(0f, -0.18f), new Vector2(1f, -0.04f), 17, MadushaUI.Muted, FontStyles.Normal, TextAlignmentOptions.Left);
            hint.text = MadushaUI.Keys("[W] [S]  choose      [Enter]  select");

            var tag = MadushaUI.Text(root, new Vector2(0.55f, 0.02f), new Vector2(0.97f, 0.065f), 17, MadushaUI.Muted, FontStyles.Italic, TextAlignmentOptions.Right);
            tag.text = "Someone out there is still listening.";

            BuildControls(root);

            // film grain and a vignette over the top, like a camera
            _grain = Overlay(root, "Grain", GrainTexture(), new Color(1f, 1f, 1f, 0.03f));


            var black = new GameObject("Black", typeof(RectTransform), typeof(Image)); black.transform.SetParent(root, false);
            MadushaUI.Rect(black, Vector2.zero, Vector2.one);
            _black = black.GetComponent<Image>(); _black.color = Color.black; _black.raycastTarget = false;
        }

        void AddItem(Transform parent, string label, System.Action action, int index, string chapter = null)
        {
            float rowHeight = GameSave.HasSave ? 0.20f : 0.25f;
            float top = 1f - index * rowHeight;
            var g = new GameObject(label, typeof(RectTransform)); g.transform.SetParent(parent, false);
            var r = MadushaUI.Rect(g, new Vector2(0f, top - rowHeight + 0.02f), new Vector2(1f, top));
            var t = MadushaUI.Text(g.transform, Vector2.zero, Vector2.one, 38, new Color(0.86f, 0.84f, 0.78f, 0.75f), FontStyles.Bold, TextAlignmentOptions.Left);
            t.characterSpacing = 14f; t.text = chapter == null ? label : $"{label}  <size=55%><color=#C8B58A>-  {chapter}</color></size>";
            var dash = MadushaUI.Line(g.transform, new Vector2(-0.02f, 0.47f), new Vector2(0.035f, 0.53f), new Color(MadushaUI.Gold.r, MadushaUI.Gold.g, MadushaUI.Gold.b, 0f));
            _items.Add(new Item { label = label, action = action, text = t, rect = r, dash = dash });
        }

        void BuildControls(Transform root)
        {
            var panel = new GameObject("Controls", typeof(RectTransform)); panel.transform.SetParent(root, false);
            MadushaUI.Rect(panel, new Vector2(0.075f, 0.14f), new Vector2(0.55f, 0.52f));
            _controlsGroup = panel.AddComponent<CanvasGroup>(); _controlsGroup.alpha = 0f; _controlsGroup.blocksRaycasts = false;
            var head = MadushaUI.Text(panel.transform, new Vector2(0f, 0.86f), new Vector2(1f, 1f), 30, MadushaUI.Gold, FontStyles.Bold, TextAlignmentOptions.Left);
            head.characterSpacing = 12f; head.text = "CONTROLS";
            string[,] rows =
            {
                { "[W] [A] [S] [D]", "Move" }, { "[Shift]", "Run" }, { "[Space]", "Jump" }, { "[E]", "Interact / pick up / read" },
                { "[F]", "Torch" }, { "[R]", "Radio" }, { "[Tab]", "Bag - eat, drop, use" }, { "[J]", "Journal - notes you found" },
                { "[M]", "Map (once you find it)" }, { "[Esc]", "Pause" },
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float y = 0.8f - i * 0.078f;
                MadushaUI.Text(panel.transform, new Vector2(0f, y - 0.07f), new Vector2(0.36f, y), 22, MadushaUI.Cream, FontStyles.Normal, TextAlignmentOptions.Left).text = MadushaUI.Keys(rows[i, 0]);
                MadushaUI.Text(panel.transform, new Vector2(0.38f, y - 0.07f), new Vector2(1f, y), 22, MadushaUI.Muted, FontStyles.Normal, TextAlignmentOptions.Left).text = rows[i, 1];
            }
            MadushaUI.Text(panel.transform, new Vector2(0f, -0.1f), new Vector2(1f, -0.02f), 18, MadushaUI.Muted, FontStyles.Normal, TextAlignmentOptions.Left).text = MadushaUI.Keys("[Esc] Back");
        }

        // ---------------- generated textures + sounds ----------------
        static Texture2D Gradient()
        {
            const int w = 256; var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < w; x++) tex.SetPixel(x, 0, new Color(1, 1, 1, Mathf.Pow(1f - x / (w - 1f), 1.4f)));
            tex.Apply(); return tex;
        }

        AudioSource Loop(AudioClip clip, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.volume = vol; s.spatialBlend = 0f; s.Play(); return s;
        }

        const int SR = 22050;
        static AudioClip StaticClip()
        {
            int n = SR * 3; var d = new float[n]; var r = new System.Random(11); float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)r.NextDouble() * 2f - 1f; lp += 0.5f * (w - lp);
                float wob = 0.6f + 0.4f * Mathf.Sin(i / (float)SR * 2.1f) * Mathf.Sin(i / (float)SR * 0.7f);
                d[i] = lp * 0.5f * wob;
            }
            int f = SR / 4; for (int i = 0; i < f; i++) { float k = i / (float)f; d[i] = d[i] * k + d[n - f + i] * (1f - k); }
            var c = AudioClip.Create("MenuStatic", n - f, 1, SR, false); var o = new float[n - f]; System.Array.Copy(d, o, n - f); c.SetData(o, 0); return c;
        }

        /// <summary>... --- ...  (SOS) on a weak 700 Hz tone, then a long pause.</summary>
        static AudioClip MorseClip()
        {
            const float unit = 0.09f;
            string code = "... --- ...";
            var on = new List<(float start, float len)>(); float t = 0.5f;
            foreach (var ch in code)
            {
                if (ch == '.') { on.Add((t, unit)); t += unit * 2f; }
                else if (ch == '-') { on.Add((t, unit * 3f)); t += unit * 4f; }
                else t += unit * 2f;
            }
            float len = t + 5f; int n = (int)(len * SR); var d = new float[n];
            foreach (var (start, l) in on)
            {
                int a = (int)(start * SR), b = Mathf.Min(n, (int)((start + l) * SR));
                for (int i = a; i < b; i++)
                {
                    float env = Mathf.Clamp01((i - a) / (SR * 0.005f)) * Mathf.Clamp01((b - i) / (SR * 0.005f));
                    d[i] = Mathf.Sin(2f * Mathf.PI * 700f * i / SR) * 0.35f * env;
                }
            }
            var c = AudioClip.Create("MenuMorse", n, 1, SR, false); c.SetData(d, 0); return c;
        }
    }
}
