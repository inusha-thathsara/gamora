using Gamora.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gamora.World
{
    [DefaultExecutionOrder(-300)]
    public sealed class CrateLock : MonoBehaviour
    {
        static CrateLock active;
        static int closedFrame = -1;
        public static bool CapturesInput => active != null || Time.frameCount == closedFrame;

        const float Travel = 75f, Tolerance = 7f;
        float sweetSpot, angle, rotation, previousSpeed, pressure, latch;
        bool released, binding, tried;
        GameObject actor;
        LootContainer crate;
        Texture2D casing, plug;
        GUIStyle label;

        void Awake()
        {
            // The mechanism stays the same when the player backs out and tries again.
            sweetSpot = Random.Range(18f, 68f) * (Random.value < .5f ? -1 : 1);
        }

        internal void Begin(LootContainer target, GameObject player)
        {
            if (CapturesInput || Time.timeScale <= 0 || !player) return;
            if (!player.TryGetComponent<FirstPersonController>(out var controller) || !controller.enabled) return;
            if (!player.TryGetComponent<Inventory.Inventory>(out _)) return;
            if (Madusha.MadushaScreenFX.Exists && Madusha.MadushaScreenFX.I.NoteBlocksInteract) return;
            if (!casing) { casing = Metal(384, false); plug = Metal(224, true); }
            active = this;
            crate = target;
            actor = player;
            released = false;
            previousSpeed = Time.timeScale;
            Time.timeScale = 0;
        }

        void Update()
        {
            if (active != this) return;
            var kb = Keyboard.current;
            if (!actor || kb == null || kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (!Application.isFocused) return;
            var mouse = Mouse.current;
            bool held = kb.eKey.isPressed || (mouse != null && mouse.leftButton.isPressed);
            if (!released && held) return; // Require a fresh press after interacting.
            released = true;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            int axis = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0)
                     - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
            float move = axis != 0 ? axis * 68f * dt : (mouse != null ? mouse.delta.ReadValue().x * .15f : 0);
            Step(move, held, dt);
        }

        internal void Step(float move, bool held, float dt)
        {
            if (active != this) return;
            if (latch > 0)
            {
                latch -= dt;
                if (latch <= 0)
                {
                    var recipient = actor;
                    Close();
                    crate.Unlock(recipient);
                }
                return;
            }
            if (!held)
            {
                binding = false;
                pressure = 0;
                rotation = Mathf.MoveTowards(rotation, 0, dt * 245f);
                angle = Mathf.Clamp(angle + move, -Travel, Travel);
                return;
            }

            tried = true;
            // A wrong angle always hits a hard stop, even if the previous attempt
            // was closer. A full quarter turn is the only way to release the latch.
            float error = Mathf.Abs(angle - sweetSpot);
            float limit = error <= Tolerance ? 90f : 5f + 71f * Mathf.Exp(-(error - Tolerance) / 38f);
            rotation = Mathf.MoveTowards(rotation, limit, dt * 112f);
            binding = limit < 90f && Mathf.Approximately(rotation, limit);
            pressure = binding ? Mathf.Min(1f, pressure + dt * 4f) : 0;
            if (rotation >= 90f) latch = .32f;
        }

        internal void Close()
        {
            if (active != this) return;
            active = null;
            closedFrame = Time.frameCount;
            Time.timeScale = previousSpeed;
            actor = null;
            rotation = pressure = latch = 0;
            binding = false;
        }

        void OnDisable() => Close();
        void OnDestroy()
        {
            if (casing) Destroy(casing);
            if (plug) Destroy(plug);
        }

        // Bake concentric bevels, lathe marks and pitting once. The plug rotates
        // independently of the fixed outer bezel without any extra scene assets.
        static Texture2D Metal(int size, bool inner)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var rng = new System.Random(size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (2f*x+1)/size-1f, v = (2f*y+1)/size-1f;
                float r = Mathf.Sqrt(u*u + v*v);
                if (r >= 1) continue;
                float light = (v-u)*.707f / Mathf.Max(.001f, r);
                float shine = Mathf.Pow(Mathf.Abs(light), 6);
                float grain = (float)rng.NextDouble();
                float brightness = .61f + .15f*(v-u) + .26f*shine + .15f*grain +
                    .035f*Mathf.Sin(r*size*2.4f) + .028f*Mathf.Sin(y*9f);
                if (r > .94f) brightness = .68f + .56f*light;
                else if (r > .92f) brightness = .25f;
                else if (r > .90f) brightness = .7f - .42f*light;
                if (!inner && r < .68f) brightness = r > .655f ? .88f + .42f*light :
                    r > .60f ? .43f - .38f*light : .06f;
                if (grain < .022f) brightness *= .45f;
                Color metal = inner ? new Color(.98f,.77f,.42f) : new Color(.79f,.55f,.26f);
                Color c = metal * brightness + Color.white * Mathf.Max(0, brightness-.93f)*.9f;
                c.a = Mathf.Clamp01((1-r)*size*.5f);
                pixels[y*size+x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        static readonly Color Ink = new Color32(15, 17, 18, 255);
        static readonly Color Steel = new Color32(143, 156, 157, 255);
        static readonly Color Gold = new Color32(255, 194, 95, 255);
        static readonly Color Ivory = new Color32(246, 238, 215, 255);

        static void Bar(float x, float y, float width, float height, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x,y,width,height), Texture2D.whiteTexture);
        }

        void Text(string text, float y, int size, Color color)
        {
            GUI.color = Color.white;
            label.fontSize = size;
            label.normal.textColor = color;
            GUI.Label(new Rect(-420,y,840,36), text, label);
        }

        static Matrix4x4 Rotate(float degrees) =>
            Matrix4x4.Rotate(Quaternion.Euler(0,0,degrees));

        void OnGUI()
        {
            if (active != this || Event.current.type != EventType.Repaint) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var prev = GUI.matrix;
            var tint = GUI.color;
            int depth = GUI.depth;
            GUI.depth = -200;
            Bar(0,0,Screen.width,Screen.height,new Color(.012f,.022f,.027f,.86f));
            float scale = Mathf.Min(Screen.width/860f, Screen.height/740f);
            var center = Matrix4x4.TRS(new Vector3(Screen.width*.5f, Screen.height*.5f,0), Quaternion.identity, Vector3.one*scale);
            GUI.matrix = center;
            Text(crate.IsEquipmentCrate ? "EQUIPMENT CRATE    /    PICK THE LOCK" : "SUPPLY CRATE    /    PICK THE LOCK", -357, 19, Gold);
            GUI.color = new Color(0,0,0,.65f);
            GUI.DrawTexture(new Rect(-193,-183,390,390), casing);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(-192,-192,384,384), casing);
            for (int i = -5; i <= 5; i++)
            {
                GUI.matrix = center * Rotate(i*15);
                Bar(-1,-165,2,i==0 ? 15 : 8,Ink);
            }
            for (int i = -1; i <= 1; i+=2)
            {
                GUI.matrix = center * Matrix4x4.Translate(new Vector3(139*i, 54, 0)) * Rotate(i*29);
                Bar(-11,-9,22,19,Ink);
                Bar(-9,-8,18,16,Steel);
                Bar(-9,-2,18,4,Ink);
            }

            float tremor = pressure * Mathf.Sin(Time.unscaledTime*56f);
            GUI.matrix = center * Rotate(rotation + tremor);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(-112,-112,224,224), plug);
            Bar(-3,-99,6,19,Ink);
            Bar(-14,-52,28,104,Ink);
            Bar(-22,-34,44,29,Ink);
            Bar(-20,19,40,32,Ink);
            Bar(-14,-52,3,71,new Color(.26f,.15f,.06f));
            // Steel tension wrench and wrapped grip.
            Bar(-10,23,23,231,Ink);
            Bar(-8,24,18,228,Steel);
            Bar(-8,24,4,228,Ivory);
            Bar(6,24,4,228,new Color(.23f,.27f,.28f));
            Bar(-15,201,32,69,Ink);
            for (int i=0; i<8; i++) Bar(-13,203+i*8,28,6,new Color(.24f,.27f,.25f));

            GUI.matrix = center * Rotate(angle - tremor*1.4f);
            Bar(-4,-232,11,238,Ink);
            Bar(-3,-232,7,235,Steel);
            Bar(-3,-232,2,232,Ivory);
            Bar(-12,-297,24,89,Ink);
            Bar(-10,-294,20,84,new Color(.42f,.21f,.09f));
            Bar(-9,-293,4,80,new Color(.64f,.36f,.16f));
            for (int i=0; i<2; i++) Bar(-11,-286+66*i,22,6,Gold);

            GUI.matrix = center;
            string hint = latch > 0 ? "Unlocked" :
                binding ? (rotation > 50 ? "Almost there. Release and adjust slightly." : "The lock binds. Release and try another angle.") :
                tried ? "The farther it turns, the closer you are." : "Adjust the pick, then hold tension to turn the cylinder.";
            Text(hint,278,21,binding ? Gold : Ivory);
            Text("Mouse or A / D   Adjust pick       Hold E or left click   Turn       Esc   Leave",321,17,Ivory);
            GUI.matrix = prev;
            GUI.color = tint;
            GUI.depth = depth;
        }
    }
}
