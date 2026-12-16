using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// An [E] target wrapped tightly around one of the team's tower devices, so OUR repair step runs first
    /// (the team's device script and scene are untouched - we call its public InteractWithDevice when our task is done).
    /// </summary>
    public class DeviceProxy : MonoBehaviour, IInteractable
    {
        public Func<string> prompt; public Action<GameObject> use;
        public string PromptText => prompt != null ? prompt() : string.Empty;
        public void Interact(GameObject interactor) { use?.Invoke(interactor); }

        public static DeviceProxy Wrap(Component device, string name)
        {
            var b = new Bounds(device.transform.position, Vector3.one * 0.6f); bool any = false;
            foreach (var c in device.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            if (!any) foreach (var r in device.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            var g = new GameObject(name); g.layer = device.gameObject.layer;
            g.transform.position = b.center;
            var box = g.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = b.size + Vector3.one * 0.3f;
            var p = g.AddComponent<DeviceProxy>();
            g.SetActive(false);
            return p;
        }
    }

    /// <summary>Mouse-driven repair screens: splicing the power cable, servicing the breaker box.</summary>
    public static class TowerTasks
    {
        static bool Over(RectTransform r) { var m = Mouse.current; return m != null && RectTransformUtility.RectangleContainsScreenPoint(r, m.position.ReadValue(), null); }
        static bool Click() { var m = Mouse.current; return m != null && m.leftButton.wasPressedThisFrame; }
        static bool Esc() { var k = Keyboard.current; bool e = k != null && k.escapeKey.wasPressedThisFrame; if (e) StoryFX.SwallowEscape(); return e; }

        public static void Shock(float dmg, string msg)
        {
            var s = StoryFX.Sfx("shock"); if (s != null) StoryFX.Play2D(s, 1f); else AudioLibrary.Play2D("Tower/sfx_electric_spark", 1f, 0.7f, 0.8f);
            StoryFX.Hurt(dmg); StoryFX.Shake(0.18f, 0.45f); MadushaScreenFX.I.WhiteFlash(0.5f);
            MadushaScreenFX.I.Message(msg, 2.6f);
        }

        static Image Box(Transform parent, Vector2 min, Vector2 max, Color c) { var i = MadushaUI.Line(parent, min, max, c); i.raycastTarget = false; return i; }

        static Image Wire(RectTransform panel, Vector3 a, Vector3 b, Color c)
        {
            var img = MadushaUI.Line(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), c);
            var rt = img.rectTransform; rt.pivot = new Vector2(0f, 0.5f);
            var la = panel.InverseTransformPoint(a); var lb = panel.InverseTransformPoint(b);
            var d = lb - la; rt.localPosition = la; rt.sizeDelta = new Vector2(d.magnitude, 9f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return img;
        }

        // ============================== CABLE SPLICE ==============================
        static readonly (string term, string name, Color col)[] Cores =
        {
            ("L1", "BROWN", new Color(0.45f, 0.25f, 0.1f)),
            ("L2", "BLACK", new Color(0.08f, 0.08f, 0.08f)),
            ("N",  "BLUE",  new Color(0.15f, 0.35f, 0.85f)),
            ("PE", "GREEN / YELLOW", new Color(0.35f, 0.7f, 0.15f)),
        };

        /// <summary>The cable from the camp is cut at the end: wire its four cores onto the generator's terminal block.
        /// Wrong terminal = a shock, and the block trips (start again).</summary>
        public static IEnumerator Splice(Transform host, Action done, Action cancelled)
        {
            var canvas = MadushaUI.MakeCanvas(host, "CableSplice", 540); var root = canvas.transform;
            var dim = MadushaUI.Line(root, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.6f));
            var panel = MadushaUI.Panel(root, "Splice", new Vector2(0.22f, 0.14f), new Vector2(0.78f, 0.88f), MadushaUI.PanelDark).rectTransform;
            var title = MadushaUI.Text(panel, new Vector2(0.04f, 0.9f), new Vector2(0.96f, 0.98f), 26, MadushaUI.Gold, FontStyles.Bold); title.text = "GENERATOR TERMINAL BLOCK";
            var sticker = MadushaUI.Text(panel, new Vector2(0.06f, 0.78f), new Vector2(0.94f, 0.89f), 19, new Color(0.1f, 0.08f, 0.02f), FontStyles.Bold);
            Box(panel, new Vector2(0.06f, 0.79f), new Vector2(0.94f, 0.885f), new Color(0.95f, 0.78f, 0.15f)).transform.SetAsLastSibling(); sticker.transform.SetAsLastSibling();
            sticker.text = "WIRING:   L1 = BROWN    L2 = BLACK    N = BLUE    PE = GREEN/YELLOW";
            var status = MadushaUI.Text(panel, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.1f), 19, MadushaUI.Cream);
            MadushaUI.Text(panel, new Vector2(0.06f, 0.7f), new Vector2(0.4f, 0.77f), 17, MadushaUI.Muted, FontStyles.Bold).text = "CABLE FROM THE CAMP";
            MadushaUI.Text(panel, new Vector2(0.6f, 0.7f), new Vector2(0.94f, 0.77f), 17, MadushaUI.Muted, FontStyles.Bold).text = "TERMINALS";

            var order = new List<int> { 0, 1, 2, 3 }; Shuffle(order);          // wires on the left, shuffled
            var tOrder = new List<int> { 0, 1, 2, 3 }; Shuffle(tOrder);        // terminals on the right, shuffled
            var wires = new RectTransform[4]; var terms = new RectTransform[4]; var wireImg = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float y0 = 0.58f - i * 0.13f;
                int w = order[i];
                var wi = Box(panel, new Vector2(0.08f, y0), new Vector2(0.28f, y0 + 0.07f), Cores[w].col); wires[w] = wi.rectTransform; wireImg[w] = wi;
                if (w == 3) Box(wi.transform, new Vector2(0.15f, 0f), new Vector2(0.3f, 1f), new Color(0.9f, 0.8f, 0.1f));
                Box(wi.transform, new Vector2(0.92f, 0.3f), new Vector2(1.08f, 0.7f), new Color(0.8f, 0.55f, 0.3f));       // stripped copper end
                int t = tOrder[i];
                var ti = Box(panel, new Vector2(0.68f, y0), new Vector2(0.9f, y0 + 0.07f), new Color(0.22f, 0.24f, 0.22f)); terms[t] = ti.rectTransform;
                Box(ti.transform, new Vector2(-0.06f, 0.25f), new Vector2(0.06f, 0.75f), new Color(0.75f, 0.75f, 0.7f));      // screw
                var lt = MadushaUI.Text(ti.transform, Vector2.zero, Vector2.one, 22, MadushaUI.Cream, FontStyles.Bold); lt.text = Cores[t].term;
            }
            int picked = -1; var done4 = new bool[4]; var lines = new List<Image>(); Image drag = null;
            status.text = "Click a wire, then the terminal it belongs on.   [Esc] leave";
            while (true)
            {
                if (Esc()) { UnityEngine.Object.Destroy(canvas.gameObject); cancelled?.Invoke(); yield break; }
                for (int w = 0; w < 4; w++) wireImg[w].color = done4[w] ? Cores[w].col * 0.6f : (w == picked || Over(wires[w])) ? Color.Lerp(Cores[w].col, Color.white, 0.35f) : Cores[w].col;
                if (drag != null) UnityEngine.Object.Destroy(drag.gameObject);
                if (picked >= 0 && Mouse.current != null)
                {
                    var mp = Mouse.current.position.ReadValue();
                    drag = Wire(panel, WireEnd(wires[picked]), new Vector3(mp.x, mp.y, 0f), Cores[picked].col);
                }
                if (Click())
                {
                    int w = -1, t = -1;
                    for (int i = 0; i < 4; i++) { if (!done4[i] && Over(wires[i])) w = i; if (Over(terms[i])) t = i; }
                    if (w >= 0) { picked = w; AudioLibrary.Play2D("UI/ui_button_click", 0.5f, 1f, 1.1f); }
                    else if (t >= 0 && picked >= 0)
                    {
                        if (t == picked)
                        {
                            done4[picked] = true;
                            lines.Add(Wire(panel, WireEnd(wires[picked]), TermEnd(terms[t]), Cores[picked].col));
                            AudioLibrary.Play2D("Tower/sfx_cable_plug_clunk", 0.8f, 1.1f, 1.2f);
                            picked = -1;
                            int left = 0; foreach (var d in done4) if (!d) left++;
                            status.text = left > 0 ? $"Tight. {left} to go." : "All four cores wired.";
                            if (left == 0) break;
                        }
                        else
                        {
                            Shock(9f, $"ZZZT! {Cores[picked].name} doesn't go on {Cores[t].term} - the block tripped. Start again.");
                            foreach (var l in lines) UnityEngine.Object.Destroy(l.gameObject); lines.Clear();
                            for (int i = 0; i < 4; i++) done4[i] = false;
                            picked = -1;
                            status.text = "Read the sticker. Click a wire, then its terminal.   [Esc] leave";
                        }
                    }
                }
                yield return null;
            }
            if (drag != null) UnityEngine.Object.Destroy(drag.gameObject);
            yield return new WaitForSeconds(0.8f);
            UnityEngine.Object.Destroy(canvas.gameObject);
            done?.Invoke();
        }

        static Vector3 WireEnd(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return (c[2] + c[3]) * 0.5f; }
        static Vector3 TermEnd(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return (c[0] + c[1]) * 0.5f; }
        static void Shuffle(List<int> l) { for (int i = l.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (l[i], l[j]) = (l[j], l[i]); } }

        // ============================== BREAKER BOX ==============================
        /// <summary>Isolate the main switch, pull the burnt fuse, fit the cave fuse, power up.
        /// Touch the fuse while the main is live and it bites.</summary>
        public static IEnumerator Breaker(Transform host, Func<bool> hasFuse, Action done, Action cancelled)
        {
            var canvas = MadushaUI.MakeCanvas(host, "BreakerBox", 540); var root = canvas.transform;
            MadushaUI.Line(root, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.6f));
            var panel = MadushaUI.Panel(root, "Breaker", new Vector2(0.3f, 0.12f), new Vector2(0.7f, 0.9f), new Color(0.16f, 0.18f, 0.16f, 0.97f)).rectTransform;
            var title = MadushaUI.Text(panel, new Vector2(0.04f, 0.91f), new Vector2(0.96f, 0.98f), 24, MadushaUI.Gold, FontStyles.Bold); title.text = "BREAKER BOX  -  TOWER FEED";
            Box(panel, new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.895f), new Color(0.85f, 0.12f, 0.08f));
            var warn = MadushaUI.Text(panel, new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.895f), 17, Color.white, FontStyles.Bold); warn.text = "DANGER - ISOLATE MAIN BEFORE SERVICING";

            // main switch
            var mainBtn = Box(panel, new Vector2(0.12f, 0.45f), new Vector2(0.42f, 0.76f), new Color(0.3f, 0.3f, 0.3f));
            var lever = Box(mainBtn.transform, new Vector2(0.3f, 0.55f), new Vector2(0.7f, 0.95f), new Color(0.75f, 0.1f, 0.08f));
            var mainTxt = MadushaUI.Text(panel, new Vector2(0.08f, 0.38f), new Vector2(0.46f, 0.45f), 18, MadushaUI.Cream, FontStyles.Bold);
            var lamp = Box(panel, new Vector2(0.24f, 0.77f), new Vector2(0.3f, 0.81f), Color.red);
            // fuse slot
            var slot = Box(panel, new Vector2(0.56f, 0.45f), new Vector2(0.88f, 0.76f), new Color(0.08f, 0.08f, 0.08f));
            var fuse = Box(slot.transform, new Vector2(0.25f, 0.15f), new Vector2(0.75f, 0.85f), new Color(0.25f, 0.18f, 0.12f));
            var scorch = Box(fuse.transform, new Vector2(0.1f, 0.35f), new Vector2(0.9f, 0.65f), new Color(0.05f, 0.04f, 0.03f));
            var fuseTxt = MadushaUI.Text(panel, new Vector2(0.52f, 0.38f), new Vector2(0.92f, 0.45f), 18, MadushaUI.Cream, FontStyles.Bold);
            var status = MadushaUI.Text(panel, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.3f), 20, MadushaUI.Cream);

            bool live = true; int stage = 0;   // 0 burnt fuse in, 1 slot empty, 2 new fuse in
            float spark = 0f;
            while (true)
            {
                if (Esc()) { UnityEngine.Object.Destroy(canvas.gameObject); cancelled?.Invoke(); yield break; }
                // visuals
                lever.rectTransform.anchorMin = new Vector2(0.3f, live ? 0.55f : 0.05f); lever.rectTransform.anchorMax = new Vector2(0.7f, live ? 0.95f : 0.45f);
                lever.color = live ? new Color(0.75f, 0.1f, 0.08f) : new Color(0.15f, 0.55f, 0.2f);
                lamp.color = live ? (Mathf.Sin(Time.time * 8f) > 0f ? Color.red : new Color(0.35f, 0f, 0f)) : new Color(0.1f, 0.1f, 0.1f);
                mainTxt.text = live ? "MAIN: <color=#ff5040>LIVE</color>" : "MAIN: <color=#60ff70>ISOLATED</color>";
                fuse.gameObject.SetActive(stage != 1);
                fuse.color = stage == 2 ? new Color(0.85f, 0.8f, 0.7f) : new Color(0.25f, 0.18f, 0.12f);
                scorch.gameObject.SetActive(stage == 0);
                fuseTxt.text = stage == 0 ? "BURNT FUSE" : stage == 1 ? "EMPTY SLOT" : "NEW FUSE";
                status.text = stage == 0 ? "The fuse is burnt black. Click it to pull it out.\nClick the main switch to flip it.   [Esc] leave"
                            : stage == 1 ? (hasFuse() ? "Click the empty slot to fit the fuse from the cave." : "You need the fuse from the cave.")
                            : live ? "Powered." : "New fuse in. Flip the main back on.";
                if (live && stage == 0 && Time.time > spark) { spark = Time.time + UnityEngine.Random.Range(0.6f, 1.6f); AudioLibrary.Play2D("Tower/sfx_electric_spark", 0.25f, 1.2f, 1.5f); }
                mainBtn.color = Over(mainBtn.rectTransform) ? new Color(0.42f, 0.42f, 0.42f) : new Color(0.3f, 0.3f, 0.3f);
                slot.color = Over(slot.rectTransform) ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.08f, 0.08f, 0.08f);

                if (Click())
                {
                    if (Over(mainBtn.rectTransform))
                    {
                        live = !live;
                        var clunk = StoryFX.Sfx("breaker_clunk");
                        if (live && stage == 2)
                        {
                            if (clunk != null) StoryFX.Play2D(clunk, 0.9f); else AudioLibrary.Play2D("Tower/sfx_fuse_insert_click", 1f, 0.8f, 0.9f);
                            status.text = "Powered.";
                            yield return new WaitForSeconds(1.2f);
                            break;
                        }
                        AudioLibrary.Play2D("Tower/sfx_fuse_insert_click", 0.9f, live ? 0.8f : 0.7f, live ? 0.9f : 0.8f);
                        if (live && stage != 2) MadushaScreenFX.I.Message(stage == 0 ? "Live again. The burnt fuse is still in." : "Live - with no fuse in. Careful.", 2f);
                    }
                    else if (Over(slot.rectTransform))
                    {
                        if (stage == 0)
                        {
                            if (live) Shock(12f, "AAGH! It's live - isolate the MAIN switch first!");
                            else { stage = 1; AudioLibrary.Play2D("Tower/sfx_fuse_insert_click", 0.8f, 1.2f, 1.3f); }
                        }
                        else if (stage == 1)
                        {
                            if (!hasFuse()) MadushaScreenFX.I.Message("No fuse. It's in the cave.", 2f);
                            else if (live) Shock(12f, "ZZZT! Never fit a fuse into a live box!");
                            else { stage = 2; AudioLibrary.Play2D("Tower/sfx_fuse_insert_click", 1f, 1f, 1.1f); }
                        }
                    }
                }
                yield return null;
            }
            UnityEngine.Object.Destroy(canvas.gameObject);
            done?.Invoke();
        }
    }
}
