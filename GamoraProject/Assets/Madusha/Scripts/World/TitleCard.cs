using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gamora.Madusha
{
    /// <summary>
    /// Cinematic location title ("T H E   J U N G L E" / Dusk) with gold ornament lines.
    /// Lives on its own object and removes itself when done, so it can never get stuck on screen.
    /// </summary>
    public class TitleCard : MonoBehaviour
    {
        public static void Show(string title, string subtitle, float delay)
        {
            if (string.IsNullOrEmpty(title)) return;
            var go = new GameObject("TitleCard");
            go.AddComponent<TitleCard>().StartCoroutine(go.GetComponent<TitleCard>().Run(title, subtitle, delay));
        }

        IEnumerator Run(string title, string subtitle, float delay)
        {
            var canvas = MadushaUI.MakeCanvas(transform, "Canvas", 520);
            var group = canvas.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            var root = canvas.transform;
            MadushaUI.Band(root, new Vector2(0.15f, 0.43f), new Vector2(0.85f, 0.71f), new Color(0f, 0f, 0f, 0.45f));
            var t1 = MadushaUI.Text(root, new Vector2(0.05f, 0.56f), new Vector2(0.95f, 0.68f), 86, MadushaUI.Cream, FontStyles.Bold | FontStyles.UpperCase);
            t1.characterSpacing = 38f; t1.text = title;
            // ornament:  ------ <> ------
            var gold = new Color(MadushaUI.Gold.r, MadushaUI.Gold.g, MadushaUI.Gold.b, 0.85f);
            var left = MadushaUI.Line(root, new Vector2(0.36f, 0.551f), new Vector2(0.49f, 0.553f), gold);
            var right = MadushaUI.Line(root, new Vector2(0.51f, 0.551f), new Vector2(0.64f, 0.553f), gold);
            var dia = MadushaUI.Line(root, new Vector2(0.5f, 0.552f), new Vector2(0.5f, 0.552f), gold);
            dia.rectTransform.sizeDelta = new Vector2(12f, 12f); dia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var t2 = MadushaUI.Text(root, new Vector2(0.1f, 0.47f), new Vector2(0.9f, 0.54f), 32, MadushaUI.Gold, FontStyles.Italic);
            t2.characterSpacing = 6f; t2.text = subtitle;

            yield return new WaitForSecondsRealtime(delay);
            // slow fade + the ornament lines growing out from the middle
            for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.4f);
                group.alpha = k;
                left.rectTransform.anchorMin = new Vector2(Mathf.Lerp(0.49f, 0.36f, k), 0.551f);
                right.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.51f, 0.64f, k), 0.553f);
                t1.characterSpacing = Mathf.Lerp(60f, 38f, k);
                yield return null;
            }
            group.alpha = 1f;
            yield return new WaitForSecondsRealtime(2.8f);
            for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) { group.alpha = 1f - t / 1.5f; yield return null; }
            Destroy(gameObject);
        }
    }
}
