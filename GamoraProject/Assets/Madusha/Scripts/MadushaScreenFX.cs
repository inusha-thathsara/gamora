using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Gamora.Madusha
{
    /// <summary>
    /// Self-contained screen overlay (creates its own canvas, no setup needed):
    /// fade, message toast, hurt flash, the paper note reader (with symbol pictures),
    /// the [J] journal of read notes, and a hint panel at the top of the screen.
    /// </summary>
    public class MadushaScreenFX : MonoBehaviour
    {
        static MadushaScreenFX _inst;
        Image _fade; Text _msg; Coroutine _msgRoutine;
        GameObject _note; Text _noteTitle, _noteBody, _noteFooter; RectTransform _noteBodyRT, _symRow;
        Image[] _symImg = new Image[6]; Text[] _symLbl = new Text[6];
        GameObject _hint; Text _hintText; RectTransform _hintTextRT;
        GameObject[] _hintRow = new GameObject[2]; Image[,] _hintImg = new Image[2, 4]; Text[] _hintRowLbl = new Text[2];
        float _noteClosedAt = -10f;
        int _noteOpenedFrame = -1;
        bool _journal; int _journalIndex;

        static readonly Color Ink = new Color(0.16f, 0.1f, 0.06f);
        public static bool Exists => _inst != null;
        public bool NoteOpen => _note != null && _note.activeSelf;
        public bool NoteBlocksInteract => NoteOpen || Time.unscaledTime - _noteClosedAt < 0.3f;

        public static MadushaScreenFX I
        {
            get
            {
                if (_inst != null) return _inst;
                var go = new GameObject("MadushaScreenFX");
                _inst = go.AddComponent<MadushaScreenFX>();
                _inst.Build();
                return _inst;
            }
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);

            var f = Panel(transform, "Fade", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
            _fade = f.GetComponent<Image>();

            // ---- hint panel (top centre) ----
            _hint = Panel(transform, "Hint", new Vector2(0.24f, 0.72f), new Vector2(0.76f, 0.93f), new Color(0.02f, 0.03f, 0.04f, 0.72f));
            _hintText = MakeText(_hint.transform, new Vector2(0.03f, 0.6f), new Vector2(0.97f, 0.97f), 22, FontStyle.Bold);
            _hintText.color = new Color(1f, 0.93f, 0.75f); _hintTextRT = (RectTransform)_hintText.transform;
            for (int r = 0; r < 2; r++)
            {
                var row = new GameObject("Row" + r, typeof(RectTransform)); row.transform.SetParent(_hint.transform, false);
                var rr = (RectTransform)row.transform;
                rr.anchorMin = new Vector2(0.03f, r == 0 ? 0.31f : 0.03f); rr.anchorMax = new Vector2(0.97f, r == 0 ? 0.59f : 0.3f); rr.offsetMin = rr.offsetMax = Vector2.zero;
                _hintRowLbl[r] = MakeText(row.transform, new Vector2(0f, 0f), new Vector2(0.26f, 1f), 17, FontStyle.Bold);
                _hintRowLbl[r].alignment = TextAnchor.MiddleRight; _hintRowLbl[r].color = new Color(0.85f, 0.85f, 0.85f);
                for (int i = 0; i < 4; i++)
                {
                    var im = Icon(row.transform, new Vector2(0.3f + i * 0.17f, 0.04f), new Vector2(0.3f + i * 0.17f + 0.14f, 0.96f));
                    _hintImg[r, i] = im;
                }
                _hintRow[r] = row;
            }
            _hint.SetActive(false);

            // ---- message toast ----
            var m = new GameObject("Message", typeof(RectTransform), typeof(Text));
            m.transform.SetParent(transform, false);
            var mt = (RectTransform)m.transform; mt.anchorMin = new Vector2(0.1f, 0.18f); mt.anchorMax = new Vector2(0.9f, 0.28f); mt.offsetMin = mt.offsetMax = Vector2.zero;
            _msg = m.GetComponent<Text>();
            _msg.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _msg.fontSize = 30; _msg.alignment = TextAnchor.MiddleCenter; _msg.color = new Color(1f, 0.92f, 0.75f, 0f);
            _msg.raycastTarget = false;
            var sh = m.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(2, -2);

            // ---- note / journal (old paper) ----
            _note = Panel(transform, "Note", new Vector2(0.27f, 0.08f), new Vector2(0.73f, 0.92f), new Color(0.86f, 0.8f, 0.64f, 0.98f));
            _noteTitle = MakeText(_note.transform, new Vector2(0.06f, 0.88f), new Vector2(0.94f, 0.97f), 32, FontStyle.Bold);
            _noteTitle.color = Ink;
            _noteBody = MakeText(_note.transform, new Vector2(0.07f, 0.12f), new Vector2(0.93f, 0.86f), 24, FontStyle.Normal);
            _noteBody.alignment = TextAnchor.UpperLeft; _noteBody.color = Ink;
            _noteBody.verticalOverflow = VerticalWrapMode.Truncate;
            _noteBody.resizeTextForBestFit = true; _noteBody.resizeTextMinSize = 14; _noteBody.resizeTextMaxSize = 24;
            _noteBody.lineSpacing = 1.05f;
            _noteBodyRT = (RectTransform)_noteBody.transform;
            var row2 = new GameObject("Symbols", typeof(RectTransform)); row2.transform.SetParent(_note.transform, false);
            _symRow = (RectTransform)row2.transform; _symRow.anchorMin = new Vector2(0.04f, 0.1f); _symRow.anchorMax = new Vector2(0.96f, 0.34f); _symRow.offsetMin = _symRow.offsetMax = Vector2.zero;
            for (int i = 0; i < _symImg.Length; i++)
            {
                _symImg[i] = Icon(_symRow, Vector2.zero, Vector2.one);
                _symImg[i].color = Ink;
                _symLbl[i] = MakeText(_symRow, Vector2.zero, Vector2.one, 18, FontStyle.Bold);
                _symLbl[i].color = Ink;
            }
            _noteFooter = MakeText(_note.transform, new Vector2(0.04f, 0.01f), new Vector2(0.96f, 0.095f), 16, FontStyle.Normal);
            _noteFooter.color = new Color(0.3f, 0.22f, 0.15f, 0.9f);
            _note.SetActive(false);
        }

        static GameObject Panel(Transform parent, string name, Vector2 min, Vector2 max, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            var im = g.GetComponent<Image>(); im.color = c; im.raycastTarget = false;
            return g;
        }

        static Image Icon(Transform parent, Vector2 min, Vector2 max)
        {
            var g = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            var im = g.GetComponent<Image>(); im.preserveAspect = true; im.raycastTarget = false;
            return im;
        }

        public static Text MakeText(Transform parent, Vector2 min, Vector2 max, int size, FontStyle style)
        {
            var g = new GameObject("Text", typeof(RectTransform), typeof(Text));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            var t = g.GetComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.fontStyle = style; t.color = new Color(0.18f, 0.12f, 0.08f); t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        // ================= notes =================
        public void ShowNote(string title, string body) => ShowNote(title, body, null, null);

        public void ShowNote(string title, string body, string[] symbols, string extraFooter)
        {
            _journal = false;
            Fill(title, body, symbols);
            _noteFooter.text = (string.IsNullOrEmpty(extraFooter) ? "" : extraFooter + "\n") + "[E]  close";
            Open();
        }

        /// <summary>Opens the journal of all notes read so far.</summary>
        public void ShowJournal(int index = -1)
        {
            if (MadushaJournal.Count == 0) { Message("Your journal is empty. Read notes with [E] to keep them here.", 2.5f); return; }
            _journal = true;
            _journalIndex = index < 0 ? MadushaJournal.Count - 1 : Mathf.Clamp(index, 0, MadushaJournal.Count - 1);
            ShowJournalPage();
            Open();
        }

        void ShowJournalPage()
        {
            var e = MadushaJournal.Notes[_journalIndex];
            Fill(e.title, e.body, e.symbols);
            _noteFooter.text = $"JOURNAL   page {_journalIndex + 1} / {MadushaJournal.Count}\n[A] / [<-]  previous      [D] / [->]  next      [J]  close";
        }

        void Fill(string title, string body, string[] symbols)
        {
            _noteTitle.text = title; _noteBody.text = body;
            int n = symbols == null ? 0 : Mathf.Min(symbols.Length, _symImg.Length);
            _symRow.gameObject.SetActive(n > 0);
            _noteBodyRT.anchorMin = new Vector2(0.07f, n > 0 ? 0.36f : 0.12f);
            for (int i = 0; i < _symImg.Length; i++)
            {
                bool on = i < n;
                _symImg[i].gameObject.SetActive(on); _symLbl[i].gameObject.SetActive(on);
                if (!on) continue;
                float w = 1f / n, x0 = i * w + w * 0.1f, x1 = (i + 1) * w - w * 0.1f;
                SetAnchors(_symImg[i].rectTransform, new Vector2(x0, 0.3f), new Vector2(x1, 1f));
                SetAnchors(_symLbl[i].rectTransform, new Vector2(i * w, 0f), new Vector2((i + 1) * w, 0.28f));
                _symImg[i].sprite = SymbolIcons.Get(symbols[i]);
                _symLbl[i].text = $"{i + 1}. {SymbolIcons.Label(symbols[i])}";
            }
        }

        static void SetAnchors(RectTransform r, Vector2 min, Vector2 max) { r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero; }

        void Open()
        {
            if (!_note.activeSelf) JungleAmbience.I?.PlayPaper();
            _noteOpenedFrame = Time.frameCount;
            _note.SetActive(true);
            _note.transform.SetAsLastSibling();
            Time.timeScale = 0f;
        }

        void Close()
        {
            _note.SetActive(false);
            Time.timeScale = 1f;
            _noteClosedAt = Time.unscaledTime;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (NoteOpen)
            {
                if (Time.frameCount <= _noteOpenedFrame) return;
                bool close = kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || (_journal && kb.jKey.wasPressedThisFrame);
                if (close) { Close(); return; }
                if (_journal)
                {
                    int dir = (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) ? 1 :
                              (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) ? -1 : 0;
                    if (dir != 0 && MadushaJournal.Count > 1)
                    {
                        _journalIndex = (_journalIndex + dir + MadushaJournal.Count) % MadushaJournal.Count;
                        ShowJournalPage(); JungleAmbience.I?.PlayPaper();
                    }
                }
            }
            else if (kb.jKey.wasPressedThisFrame && !MadushaInventoryUI.IsOpenNow && Time.timeScale > 0f)
                ShowJournal();
        }

        // ================= hint panel =================
        /// <summary>Shows a hint at the top of the screen. Rows of symbols are optional.
        /// codeRow = what it should be, nowRow = what it is now (nowOk tints each green/red).</summary>
        public void SetHint(string text, string codeLabel = null, string[] codeRow = null, string nowLabel = null, string[] nowRow = null, bool[] nowOk = null)
        {
            if (!_hint.activeSelf) _hint.SetActive(true);
            _hintText.text = text;
            bool rows = codeRow != null || nowRow != null;
            _hintTextRT.anchorMin = new Vector2(0.03f, rows ? 0.6f : 0.05f);
            FillRow(0, codeLabel, codeRow, null, new Color(1f, 0.85f, 0.45f));
            FillRow(1, nowLabel, nowRow, nowOk, Color.white);
        }

        void FillRow(int r, string label, string[] syms, bool[] ok, Color baseColor)
        {
            _hintRow[r].SetActive(syms != null);
            if (syms == null) return;
            _hintRowLbl[r].text = label ?? "";
            for (int i = 0; i < 4; i++)
            {
                var im = _hintImg[r, i];
                bool on = i < syms.Length && !string.IsNullOrEmpty(syms[i]);
                im.gameObject.SetActive(on);
                if (!on) continue;
                im.sprite = SymbolIcons.Get(syms[i]);
                im.color = ok != null && i < ok.Length ? (ok[i] ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.45f, 0.4f)) : baseColor;
            }
        }

        public void ClearHint() { if (_hint != null && _hint.activeSelf) _hint.SetActive(false); }

        // ================= toast / fades =================
        public void Message(string text, float seconds = 2.5f)
        {
            if (_msgRoutine != null) StopCoroutine(_msgRoutine);
            _msgRoutine = StartCoroutine(MessageRoutine(text, seconds));
        }

        IEnumerator MessageRoutine(string text, float seconds)
        {
            _msg.text = text;
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { SetMsgAlpha(t / 0.25f); yield return null; }
            SetMsgAlpha(1); yield return new WaitForSecondsRealtime(seconds);
            for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime) { SetMsgAlpha(1 - t / 0.5f); yield return null; }
            SetMsgAlpha(0);
        }
        void SetMsgAlpha(float a) { var c = _msg.color; c.a = a; _msg.color = c; }

        public IEnumerator FadeTo(float alpha, float seconds, Color? color = null)
        {
            var c = color ?? Color.black; float start = _fade.color.a;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            { c.a = Mathf.Lerp(start, alpha, t / seconds); _fade.color = c; yield return null; }
            c.a = alpha; _fade.color = c;
        }

        /// <summary>Quick red flash when the player gets hurt.</summary>
        public void HurtFlash() => StartCoroutine(Flash());
        IEnumerator Flash()
        {
            var red = new Color(0.7f, 0f, 0f);
            yield return FadeTo(0.35f, 0.06f, red);
            yield return FadeTo(0f, 0.35f, red);
        }

        /// <summary>Short bright flash (lightning).</summary>
        public void WhiteFlash(float strength = 0.35f) => StartCoroutine(WFlash(strength));
        IEnumerator WFlash(float s)
        {
            var c = new Color(0.85f, 0.9f, 1f);
            yield return FadeTo(s, 0.04f, c);
            yield return FadeTo(0f, 0.25f, c);
        }
    }
}
