using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gamora.Madusha
{
    /// <summary>
    /// One consistent game-UI style for everything Madusha draws on screen:
    /// TextMeshPro text with a soft drop shadow, rounded dark panels with a thin gold edge, highlighted [KEY] hints.
    /// </summary>
    public static class MadushaUI
    {
        public static readonly Color Cream = new Color(0.98f, 0.94f, 0.86f);
        public static readonly Color Gold = new Color(1f, 0.79f, 0.38f);
        public static readonly Color Muted = new Color(0.72f, 0.74f, 0.7f);
        public static readonly Color Ink = new Color(0.17f, 0.11f, 0.06f);
        public static readonly Color PanelDark = new Color(0.035f, 0.045f, 0.04f, 0.86f);

        static Sprite _round, _ring, _soft;

        public static Canvas MakeCanvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MadushaCanvasTag>();                    // so cutscenes know which canvases are ours (and hide the rest)
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;
            return c;
        }

        public static RectTransform Rect(GameObject g, Vector2 min, Vector2 max)
        {
            var r = (RectTransform)g.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        /// <summary>Game text: TextMeshPro, soft shadow so it reads on any background.</summary>
        public static TextMeshProUGUI Text(Transform parent, Vector2 min, Vector2 max, float size, Color color,
                                           FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Center, bool shadow = true)
        {
            var g = new GameObject("Text", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            Rect(g, min, max);
            var t = g.AddComponent<TextMeshProUGUI>();
            t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal; t.richText = true; t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Overflow;
            if (shadow && t.fontSharedMaterial != null)
            {
                var m = new Material(t.fontSharedMaterial);
                m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.75f));
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
                m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.2f);
                m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.45f);
                t.fontSharedMaterial = m;
            }
            return t;
        }

        /// <summary>Rounded panel. edge = thin gold outline.</summary>
        public static Image Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color, bool edge = true)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            Rect(g, min, max);
            var im = g.GetComponent<Image>(); im.sprite = Round(); im.type = Image.Type.Sliced; im.color = color; im.raycastTarget = false;
            if (edge)
            {
                var e = new GameObject("Edge", typeof(RectTransform), typeof(Image));
                e.transform.SetParent(g.transform, false);
                Rect(e, Vector2.zero, Vector2.one);
                var ei = e.GetComponent<Image>(); ei.sprite = Ring(); ei.type = Image.Type.Sliced; ei.color = new Color(Gold.r, Gold.g, Gold.b, 0.55f); ei.raycastTarget = false;
            }
            return im;
        }

        /// <summary>A soft horizontal band that fades out to the sides (for subtitles / messages).</summary>
        public static Image Band(Transform parent, Vector2 min, Vector2 max, Color color)
        {
            var g = new GameObject("Band", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            Rect(g, min, max);
            var im = g.GetComponent<Image>(); im.sprite = Soft(); im.color = color; im.raycastTarget = false;
            return im;
        }

        public static Image Line(Transform parent, Vector2 min, Vector2 max, Color color)
        {
            var g = new GameObject("Line", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            Rect(g, min, max);
            var im = g.GetComponent<Image>(); im.color = color; im.raycastTarget = false;
            return im;
        }

        /// <summary>Makes every [KEY] stand out, e.g. "[E] read" -> gold bold [E].</summary>
        public static string Keys(string s, string hex = "#FFC857")
            => string.IsNullOrEmpty(s) ? s : Regex.Replace(s, @"\[([^\]\[]{1,12})\]", $"<b><color={hex}>[$1]</color></b>");

        // ---------- generated sprites ----------
        static Sprite Round() => _round != null ? _round : (_round = Make(64, 18f, false));
        static Sprite Ring() => _ring != null ? _ring : (_ring = Make(64, 18f, true));

        static Sprite Make(int n, float radius, bool ring)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - radius));
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;          // < 0 inside
                    float a = Mathf.Clamp01(0.5f - d);
                    if (ring) a *= Mathf.Clamp01(0.5f + (d + 1.6f));           // only a ~1.5 px edge
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            float b = radius + 2f;
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite Soft()
        {
            if (_soft != null) return _soft;
            const int w = 128, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = 1f - Mathf.Abs(x / (w - 1f) * 2f - 1f), fy = 1f - Mathf.Abs(y / (h - 1f) * 2f - 1f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fx * 2.2f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fy * 2.5f));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return _soft = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
