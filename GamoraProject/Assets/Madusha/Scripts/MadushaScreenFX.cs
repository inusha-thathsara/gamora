using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Gamora.Madusha
{
    /// <summary>
    /// Self-contained screen fade + message toast (creates its own overlay canvas).
    /// Used by the rest spot, cooking pot, traps and scene exit. No setup needed.
    /// </summary>
    public class MadushaScreenFX : MonoBehaviour
    {
        static MadushaScreenFX _inst;
        Image _fade; Text _msg; Coroutine _msgRoutine;
        GameObject _note; Text _noteTitle, _noteBody;
        float _noteClosedAt = -10f;
        int _noteOpenedFrame = -1;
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
            gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

            var f = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            f.transform.SetParent(transform, false);
            var rt = (RectTransform)f.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _fade = f.GetComponent<Image>(); _fade.color = new Color(0, 0, 0, 0); _fade.raycastTarget = false;

            var m = new GameObject("Message", typeof(RectTransform), typeof(Text));
            m.transform.SetParent(transform, false);
            var mt = (RectTransform)m.transform; mt.anchorMin = new Vector2(0.1f, 0.18f); mt.anchorMax = new Vector2(0.9f, 0.28f); mt.offsetMin = mt.offsetMax = Vector2.zero;
            _msg = m.GetComponent<Text>();
            _msg.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _msg.fontSize = 30; _msg.alignment = TextAnchor.MiddleCenter; _msg.color = new Color(1f, 0.92f, 0.75f, 0f);
            _msg.raycastTarget = false;
            var sh = m.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(2, -2);

            // note overlay (old paper)
            _note = new GameObject("Note", typeof(RectTransform), typeof(Image));
            _note.transform.SetParent(transform, false);
            var nr = (RectTransform)_note.transform; nr.anchorMin = new Vector2(0.28f, 0.12f); nr.anchorMax = new Vector2(0.72f, 0.88f); nr.offsetMin = nr.offsetMax = Vector2.zero;
            _note.GetComponent<Image>().color = new Color(0.86f, 0.8f, 0.64f, 0.97f);
            _noteTitle = MakeText(_note.transform, new Vector2(0.08f, 0.84f), new Vector2(0.92f, 0.95f), 30, FontStyle.Bold);
            _noteBody = MakeText(_note.transform, new Vector2(0.08f, 0.1f), new Vector2(0.92f, 0.82f), 22, FontStyle.Italic);
            _noteBody.alignment = TextAnchor.UpperLeft;
            var hint = MakeText(_note.transform, new Vector2(0.08f, 0.02f), new Vector2(0.92f, 0.09f), 16, FontStyle.Normal);
            hint.text = "[E] / [Esc]  close"; hint.color = new Color(0.25f, 0.2f, 0.15f, 0.8f);
            _note.SetActive(false);
        }

        Text MakeText(Transform parent, Vector2 min, Vector2 max, int size, FontStyle style)
        {
            var g = new GameObject("Text", typeof(RectTransform), typeof(Text));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            var t = g.GetComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.fontStyle = style; t.color = new Color(0.18f, 0.12f, 0.08f); t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        public void ShowNote(string title, string body)
        {
            _noteTitle.text = title; _noteBody.text = body;
            _noteOpenedFrame = Time.frameCount;
            _note.SetActive(true);
            Time.timeScale = 0f;
            JungleAmbience.I?.PlayPaper();
        }

        void Update()
        {
            if (!NoteOpen) return;
            if (Time.frameCount <= _noteOpenedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && Time.unscaledTime > 0 && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
            {
                _note.SetActive(false);
                Time.timeScale = 1f;
                _noteClosedAt = Time.unscaledTime;
            }
        }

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
    }
}
