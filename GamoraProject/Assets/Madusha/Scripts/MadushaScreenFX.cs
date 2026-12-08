using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Gamora.Madusha
{
    /// <summary>
    /// Self-contained screen overlay (creates its own canvas, no setup needed):
    /// fade, cinematic letterbox bars, message toast, hurt / lightning flash, the paper note reader (with symbol pictures),
    /// the [J] journal of read notes, and a hint panel at the top of the screen. Styled with MadushaUI.
    /// </summary>
    public class MadushaScreenFX : MonoBehaviour
    {
        static MadushaScreenFX _inst;
        Image _fade; RectTransform _barTop, _barBottom; Coroutine _barsRoutine;
        CanvasGroup _toast; TextMeshProUGUI _msg; Coroutine _msgRoutine;
        GameObject _note; TextMeshProUGUI _noteTitle, _noteBody, _noteFooter; RectTransform _noteBodyRT, _symRow;
        Image[] _symImg = new Image[6]; TextMeshProUGUI[] _symLbl = new TextMeshProUGUI[6];
        GameObject _hint; TextMeshProUGUI _hintText; RectTransform _hintTextRT;
        GameObject[] _hintRow = new GameObject[2]; Image[,] _hintImg = new Image[2, 4]; TextMeshProUGUI[] _hintRowLbl = new TextMeshProUGUI[2];
        float _noteClosedAt = -10f;
        int _noteOpenedFrame = -1;
        bool _journal; int _journalIndex;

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
            var canvas = MadushaUI.MakeCanvas(transform, "Canvas", 500).transform;

            // ---- fade ----
            var f = new GameObject("Fade", typeof(RectTransform), typeof(Image)); f.transform.SetParent(canvas, false);
            MadushaUI.Rect(f, Vector2.zero, Vector2.one);
            _fade = f.GetComponent<Image>(); _fade.color = new Color(0, 0, 0, 0); _fade.raycastTarget = false;

            // ---- cinematic letterbox bars ----
            _barTop = MadushaUI.Line(canvas, new Vector2(0f, 1f), new Vector2(1f, 1f), Color.black).rectTransform;
            _barBottom = MadushaUI.Line(canvas, new Vector2(0f, 0f), new Vector2(1f, 0f), Color.black).rectTransform;

            // ---- hint panel (top centre) ----
            _hint = MadushaUI.Panel(canvas, "Hint", new Vector2(0.27f, 0.74f), new Vector2(0.73f, 0.92f), MadushaUI.PanelDark).gameObject;
            _hintText = MadushaUI.Text(_hint.transform, new Vector2(0.04f, 0.6f), new Vector2(0.96f, 0.95f), 22, MadushaUI.Cream, FontStyles.Bold);
            _hintTextRT = _hintText.rectTransform;
            for (int r = 0; r < 2; r++)
            {
                var row = new GameObject("Row" + r, typeof(RectTransform)); row.transform.SetParent(_hint.transform, false);
                MadushaUI.Rect(row, new Vector2(0.03f, r == 0 ? 0.31f : 0.04f), new Vector2(0.97f, r == 0 ? 0.59f : 0.3f));
                _hintRowLbl[r] = MadushaUI.Text(row.transform, new Vector2(0f, 0f), new Vector2(0.27f, 1f), 17, MadushaUI.Muted, FontStyles.Bold | FontStyles.SmallCaps, TextAlignmentOptions.Right);
                for (int i = 0; i < 4; i++) _hintImg[r, i] = Icon(row.transform, new Vector2(0.3f + i * 0.17f, 0.04f), new Vector2(0.3f + i * 0.17f + 0.14f, 0.96f));
                _hintRow[r] = row;
            }
            _hint.SetActive(false);

            // ---- message toast (soft band, bottom) ----
            var tg = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup)); tg.transform.SetParent(canvas, false);
            MadushaUI.Rect(tg, new Vector2(0.15f, 0.17f), new Vector2(0.85f, 0.25f));
            _toast = tg.GetComponent<CanvasGroup>(); _toast.alpha = 0f; _toast.blocksRaycasts = false;
            MadushaUI.Band(tg.transform, new Vector2(0.05f, -0.15f), new Vector2(0.95f, 1.15f), new Color(0f, 0f, 0f, 0.62f));
            MadushaUI.Line(tg.transform, new Vector2(0.3f, 1.02f), new Vector2(0.7f, 1.04f), new Color(MadushaUI.Gold.r, MadushaUI.Gold.g, MadushaUI.Gold.b, 0.5f));
            _msg = MadushaUI.Text(tg.transform, new Vector2(0.06f, 0f), new Vector2(0.94f, 1f), 29, MadushaUI.Cream);

            // ---- note / journal (old paper) ----
            var paper = MadushaUI.Panel(canvas, "Note", new Vector2(0.28f, 0.07f), new Vector2(0.72f, 0.93f), new Color(0.88f, 0.82f, 0.66f, 0.98f), edge: false);
            _note = paper.gameObject;
            var border = MadushaUI.Panel(_note.transform, "Border", new Vector2(0.02f, 0.015f), new Vector2(0.98f, 0.985f), new Color(0f, 0f, 0f, 0f), edge: true);
            border.transform.GetChild(0).GetComponent<Image>().color = new Color(0.45f, 0.32f, 0.18f, 0.6f);
            _noteTitle = MadushaUI.Text(_note.transform, new Vector2(0.07f, 0.875f), new Vector2(0.93f, 0.965f), 36, MadushaUI.Ink, FontStyles.Bold, shadow: false);
            MadushaUI.Line(_note.transform, new Vector2(0.2f, 0.868f), new Vector2(0.8f, 0.871f), new Color(0.45f, 0.32f, 0.18f, 0.7f));
            _noteBody = MadushaUI.Text(_note.transform, new Vector2(0.08f, 0.12f), new Vector2(0.92f, 0.85f), 26, MadushaUI.Ink, FontStyles.Italic, TextAlignmentOptions.TopLeft, shadow: false);
            _noteBody.enableAutoSizing = true; _noteBody.fontSizeMin = 16; _noteBody.fontSizeMax = 27; _noteBody.lineSpacing = 6f;
            _noteBodyRT = _noteBody.rectTransform;
            var row2 = new GameObject("Symbols", typeof(RectTransform)); row2.transform.SetParent(_note.transform, false);
            _symRow = MadushaUI.Rect(row2, new Vector2(0.05f, 0.11f), new Vector2(0.95f, 0.34f));
            for (int i = 0; i < _symImg.Length; i++)
            {
                _symImg[i] = Icon(_symRow, Vector2.zero, Vector2.one); _symImg[i].color = MadushaUI.Ink;
                _symLbl[i] = MadushaUI.Text(_symRow, Vector2.zero, Vector2.one, 18, MadushaUI.Ink, FontStyles.Bold, shadow: false);
            }
            _noteFooter = MadushaUI.Text(_note.transform, new Vector2(0.05f, 0.02f), new Vector2(0.95f, 0.1f), 17, new Color(0.35f, 0.25f, 0.15f), FontStyles.Normal, shadow: false);
            _note.SetActive(false);
        }

        static Image Icon(Transform parent, Vector2 min, Vector2 max)
        {
            var g = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            MadushaUI.Rect(g, min, max);
            var im = g.GetComponent<Image>(); im.preserveAspect = true; im.raycastTarget = false;
            return im;
        }

        /// <summary>Kept for older callers: makes a styled text element.</summary>
        public static TextMeshProUGUI MakeText(Transform parent, Vector2 min, Vector2 max, int size, FontStyle style)
        {
            var fs = style == FontStyle.Bold ? FontStyles.Bold : style == FontStyle.Italic ? FontStyles.Italic : style == FontStyle.BoldAndItalic ? FontStyles.Bold | FontStyles.Italic : FontStyles.Normal;
            return MadushaUI.Text(parent, min, max, size, MadushaUI.Cream, fs);
        }

        // ================= notes =================
        public void ShowNote(string title, string body) => ShowNote(title, body, null, null);

        public void ShowNote(string title, string body, string[] symbols, string extraFooter)
        {
            _journal = false;
            Fill(title, body, symbols);
            _noteFooter.text = MadushaUI.Keys((string.IsNullOrEmpty(extraFooter) ? "" : extraFooter + "\n") + "[E]  close", "#7A2E12");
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
            _noteFooter.text = MadushaUI.Keys($"<b>JOURNAL</b>   page {_journalIndex + 1} / {MadushaJournal.Count}\n[A] previous      [D] next      [J] close", "#7A2E12");
        }

        void Fill(string title, string body, string[] symbols)
        {
            _noteTitle.text = title; _noteBody.text = body;
            int n = symbols == null ? 0 : Mathf.Min(symbols.Length, _symImg.Length);
            _symRow.gameObject.SetActive(n > 0);
            _noteBodyRT.anchorMin = new Vector2(0.08f, n > 0 ? 0.36f : 0.12f);
            for (int i = 0; i < _symImg.Length; i++)
            {
                bool on = i < n;
                _symImg[i].gameObject.SetActive(on); _symLbl[i].gameObject.SetActive(on);
                if (!on) continue;
                float w = 1f / n, x0 = i * w + w * 0.1f, x1 = (i + 1) * w - w * 0.1f;
                MadushaUI.Rect(_symImg[i].gameObject, new Vector2(x0, 0.3f), new Vector2(x1, 1f));
                MadushaUI.Rect(_symLbl[i].gameObject, new Vector2(i * w, 0f), new Vector2((i + 1) * w, 0.28f));
                _symImg[i].sprite = SymbolIcons.Get(symbols[i]);
                _symLbl[i].text = $"{i + 1}. {SymbolIcons.Label(symbols[i])}";
            }
        }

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
                if (Time.frameCount <= _noteOpenedFrame) return;      // don't close on the same [E] press that opened it
                bool close = kb.eKey.wasPressedThisFrame || (_journal && kb.jKey.wasPressedThisFrame);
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
        public void SetHint(string text, string codeLabel = null, string[] codeRow = null, string nowLabel = null, string[] nowRow = null, bool[] nowOk = null)
        {
            if (!_hint.activeSelf) _hint.SetActive(true);
            _hintText.text = MadushaUI.Keys(text);
            bool rows = codeRow != null || nowRow != null;
            _hintTextRT.anchorMin = new Vector2(0.04f, rows ? 0.6f : 0.06f);
            FillRow(0, codeLabel, codeRow, null, MadushaUI.Gold);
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

        // ================= toast / fades / letterbox =================
        public void Message(string text, float seconds = 2.5f)
        {
            if (_msgRoutine != null) StopCoroutine(_msgRoutine);
            _msgRoutine = StartCoroutine(MessageRoutine(text, seconds));
        }

        IEnumerator MessageRoutine(string text, float seconds)
        {
            _msg.text = MadushaUI.Keys(text);
            _toast.transform.SetAsLastSibling();
            if (NoteOpen) _note.transform.SetAsLastSibling();
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { _toast.alpha = t / 0.25f; yield return null; }
            _toast.alpha = 1f; yield return new WaitForSecondsRealtime(seconds);
            for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime) { _toast.alpha = 1f - t / 0.5f; yield return null; }
            _toast.alpha = 0f;
        }

        int _fadeToken;
        /// <summary>Fades the full-screen layer. A newer fade always takes over from an older one (so a flash can never get stuck on screen).</summary>
        public IEnumerator FadeTo(float alpha, float seconds, Color? color = null)
        {
            int token = ++_fadeToken;
            var c = color ?? Color.black; float start = _fade.color.a;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (token != _fadeToken) yield break;
                c.a = Mathf.Lerp(start, alpha, t / seconds); _fade.color = c; yield return null;
            }
            if (token != _fadeToken) yield break;
            c.a = alpha; _fade.color = c;
        }

        /// <summary>True while the screen is faded to black (cutscene cuts).</summary>
        public bool IsBlack => _fade != null && _fade.color.a > 0.5f && _fade.color.r < 0.2f;

        /// <summary>Cinematic black bars top and bottom (on = slide in, off = slide out).</summary>
        public void Letterbox(bool on, float seconds = 0.8f)
        {
            if (_barsRoutine != null) StopCoroutine(_barsRoutine);
            _barsRoutine = StartCoroutine(Bars(on ? 0.11f : 0f, seconds));
        }

        IEnumerator Bars(float target, float seconds)
        {
            float start = _barTop.anchorMin.y < 1f ? 1f - _barTop.anchorMin.y : 0f;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) { SetBars(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / seconds))); yield return null; }
            SetBars(target);
        }

        void SetBars(float h)
        {
            _barTop.anchorMin = new Vector2(0f, 1f - h); _barTop.anchorMax = Vector2.one; _barTop.offsetMin = _barTop.offsetMax = Vector2.zero;
            _barBottom.anchorMin = Vector2.zero; _barBottom.anchorMax = new Vector2(1f, h); _barBottom.offsetMin = _barBottom.offsetMax = Vector2.zero;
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
        public void WhiteFlash(float strength = 0.35f) { if (!IsBlack) StartCoroutine(WFlash(strength)); }
        IEnumerator WFlash(float s)
        {
            var c = new Color(0.85f, 0.9f, 1f);
            yield return FadeTo(s, 0.04f, c);
            yield return FadeTo(0f, 0.25f, c);
        }
    }
}
