using System.Collections;
using UnityEngine;
using UnityEngine.UI;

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
