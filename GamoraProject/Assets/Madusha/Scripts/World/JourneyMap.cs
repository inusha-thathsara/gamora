using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gamora.Madusha
{
    /// <summary>
    /// Between two scenes: an old survival map of the island fades in, the route you already walked is drawn faintly,
    /// and a dotted line travels from where you were to where you are going, ending on a pulsing marker with the place name.
    /// </summary>
    public static class JourneyMap
    {
        public static readonly Dictionary<string, Vector2> Places = new()
        {
            { "Beach", new Vector2(0.27f, 0.2f) }, { "Jungle", new Vector2(0.4f, 0.43f) }, { "Cave", new Vector2(0.5f, 0.6f) },
            { "ArmyCamp", new Vector2(0.66f, 0.47f) }, { "TowerSite", new Vector2(0.76f, 0.76f) },
        };
        public static readonly Dictionary<string, string> Names = new()
        {
            { "Beach", "THE BEACH" }, { "Jungle", "THE JUNGLE" }, { "Cave", "THE CAVE" }, { "ArmyCamp", "ARMY CAMP" }, { "TowerSite", "RADIO TOWER" },
        };
        public static readonly string[] Route = { "Beach", "Jungle", "Cave", "ArmyCamp", "TowerSite" };
        static Sprite _island, _dot;

        public static bool Knows(string scene) => scene != null && Places.ContainsKey(scene);

        public static IEnumerator Play(string from, string to, Transform owner)
        {
            if (!Knows(from) || !Knows(to)) yield break;
            var canvas = MadushaUI.MakeCanvas(owner, "JourneyMap", 512);
            var group = canvas.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false;
            var root = canvas.transform;
            var bg = new GameObject("Bg", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(root, false);
            MadushaUI.Rect(bg, Vector2.zero, Vector2.one); bg.GetComponent<Image>().color = Color.black;

            // map sheet (kept square-ish in the middle of the screen)
            var sheet = new GameObject("Sheet", typeof(RectTransform), typeof(Image)); sheet.transform.SetParent(root, false);
            var sr = MadushaUI.Rect(sheet, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)); sr.sizeDelta = new Vector2(860f, 860f);
            var si = sheet.GetComponent<Image>(); si.sprite = Island(); si.raycastTarget = false;
            var edge = MadushaUI.Panel(sheet.transform, "Frame", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
            MadushaUI.Text(sheet.transform, new Vector2(0f, 0.92f), new Vector2(1f, 0.99f), 26, new Color(0.25f, 0.18f, 0.1f), FontStyles.Bold | FontStyles.SmallCaps, shadow: false).text = "Survivor's map";

            // the route already walked (faint)
            int a = System.Array.IndexOf(Route, from == "Jungle" && to == "ArmyCamp" ? "Cave" : from), b = System.Array.IndexOf(Route, to);
            for (int i = 1; i < Route.Length; i++)
                if (i <= Mathf.Max(a, 0)) Dots(sheet.transform, Places[Route[i - 1]], Places[Route[i]], new Color(0.3f, 0.2f, 0.12f, 0.35f), 1f);
            foreach (var kv in Places) Marker(sheet.transform, kv.Value, new Color(0.3f, 0.2f, 0.12f, 0.6f), 14f);

            // fade in
            for (float t = 0; t < 0.7f; t += Time.unscaledDeltaTime) { group.alpha = t / 0.7f; yield return null; }
            group.alpha = 1f;

            // dotted line travelling from -> to (through the cave on the way from the jungle)
            var pts = new List<Vector2> { Places[from] };
            if (from == "Jungle" && to == "ArmyCamp") pts.Add(Places["Cave"]);
            pts.Add(Places[to]);
            var red = new Color(0.62f, 0.1f, 0.06f, 0.95f);
            var all = new List<Image>();
            for (int i = 1; i < pts.Count; i++) all.AddRange(Dots(sheet.transform, pts[i - 1], pts[i], red, 0f));
            for (float t = 0; t < 1.8f; t += Time.unscaledDeltaTime)
            {
                int show = Mathf.RoundToInt(all.Count * Mathf.SmoothStep(0f, 1f, t / 1.8f));
                for (int i = 0; i < all.Count; i++) { var c = all[i].color; c.a = i < show ? 0.95f : 0f; all[i].color = c; }
                yield return null;
            }
            foreach (var d in all) { var c = d.color; c.a = 0.95f; d.color = c; }

            // destination marker pulses + name
            var mk = Marker(sheet.transform, Places[to], red, 26f);
            var lbl = MadushaUI.Text(sheet.transform, Places[to] + new Vector2(-0.2f, 0.03f), Places[to] + new Vector2(0.2f, 0.09f), 30, new Color(0.35f, 0.08f, 0.04f), FontStyles.Bold, shadow: false);
            lbl.characterSpacing = 8f; lbl.text = Names[to];
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
            {
                float s = 26f + Mathf.Sin(t * 8f) * 6f; mk.rectTransform.sizeDelta = new Vector2(s, s);
                yield return null;
            }
            for (float t = 0; t < 0.7f; t += Time.unscaledDeltaTime) { group.alpha = 1f - t / 0.7f; yield return null; }
            Object.Destroy(canvas.gameObject);
        }

        public static List<Image> Dots(Transform parent, Vector2 a, Vector2 b, Color c, float alpha)
        {
            var list = new List<Image>();
            int n = Mathf.Max(4, Mathf.RoundToInt(Vector2.Distance(a, b) / 0.022f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n) + new Vector2(0f, Mathf.Sin(i * 0.9f) * 0.006f);   // a slightly wobbly hand-drawn line
                var im = Marker(parent, p, new Color(c.r, c.g, c.b, alpha), 9f);
                list.Add(im);
            }
            return list;
        }

        public static Image Marker(Transform parent, Vector2 p, Color c, float size)
        {
            var g = new GameObject("Dot", typeof(RectTransform), typeof(Image)); g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = p; r.sizeDelta = new Vector2(size, size);
            var im = g.GetComponent<Image>(); im.sprite = Dot(); im.color = c; im.raycastTarget = false;
            return im;
        }

        static Sprite Dot()
        {
            if (_dot != null) return _dot;
            const int n = 32; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((1f - d) * 6f) * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return _dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Hand-drawn style island on old paper (generated once).</summary>
        public static Sprite Island()
        {
            if (_island != null) return _island;
            const int n = 512; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n]; var rng = new System.Random(3);
            var paper = new Color(0.86f, 0.79f, 0.62f); var sea = new Color(0.62f, 0.68f, 0.62f); var land = new Color(0.55f, 0.62f, 0.4f);
            var sand = new Color(0.9f, 0.82f, 0.6f); var ink = new Color(0.3f, 0.21f, 0.12f); var mount = new Color(0.52f, 0.45f, 0.35f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n - 0.5f, v = y / (float)n - 0.5f;
                    float ang = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v);
                    float R = 0.36f + 0.05f * Mathf.Sin(ang * 3f + 0.5f) + 0.03f * Mathf.Sin(ang * 7f + 2f) + 0.015f * Mathf.Sin(ang * 13f);
                    Color c = Color.Lerp(sea, paper, 0.35f);
                    if (r < R) c = Color.Lerp(land, paper, 0.25f);
                    if (r < R && r > R - 0.02f) c = sand;
                    if (Mathf.Abs(r - R) < 0.003f) c = ink;                                          // coastline
                    if (r > R + 0.01f && Mathf.Abs(Mathf.Sin((r - R) * 220f)) < 0.08f && r < R + 0.06f) c = Color.Lerp(c, ink, 0.35f);   // wave lines
                    float mx = u - 0.26f, my = v - 0.26f;                                            // mountain near the tower
                    if (mx * mx + my * my < 0.012f) c = Color.Lerp(c, mount, 0.7f);
                    c = Color.Lerp(c, paper, 0.15f) * (0.93f + (float)rng.NextDouble() * 0.07f);     // paper grain
                    float border = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                    if (border > 0.485f) c = Color.Lerp(c, ink, 0.6f);
                    c.a = 1f;
                    px[y * n + x] = c;
                }
            tex.SetPixels32(px); tex.Apply();
            return _island = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
