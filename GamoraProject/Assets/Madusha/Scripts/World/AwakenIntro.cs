using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// "Waking up hurt" - only at the very start of the game (the Beach, after the shipwreck):
    /// black, heartbeat and ringing ears -> the eyes open slowly and close again a few times on a faded, grainy,
    /// blood-red old-film world -> the player crawls a little -> struggles up and gets control while the colour returns.
    /// The first time they then start walking, a MemoryFlash shows what happened (the profile's memory text).
    /// </summary>
    public class AwakenIntro : MonoBehaviour
    {
        static readonly Quaternion Lying = Quaternion.Euler(4f, 25f, 72f);
        FirstPersonController _fpc; SceneLookProfile _p; Transform _cam; Vector3 _camPos; Quaternion _camRot; bool _finished; float _skipHeld;
        RawImage _black, _red; float _open; bool _restDone;           // _open: 0 = eyes shut (black), 1 = open
        AudioSource _ring, _breath;

        public void Begin(FirstPersonController fpc, SceneLookProfile p)
        {
            _fpc = fpc; _p = p;
            BuildOverlay();
            _fpc.enabled = false;
            StartCoroutine(Run());
        }

        void Update()
        {
            if (!_finished)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                _skipHeld = kb != null && kb.spaceKey.isPressed ? _skipHeld + Time.unscaledDeltaTime : 0f;
                if (_skipHeld > 0.7f) ForceFinish();
            }
            if (_black == null) return;
            // old film: the darkness breathes and flickers a tiny bit
            float flicker = (Mathf.PerlinNoise(Time.time * 7f, 0.3f) - 0.5f) * 0.06f;
            _black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - _open + flicker * (_open > 0.02f ? 1f : 0f)));
        }

        IEnumerator Run()
        {
            yield return null;                                     // let every Start() run first (inventory, spawn...)
            var fx = MadushaScreenFX.I;
            var cc = _fpc.GetComponent<CharacterController>();
            var cam = Camera.main != null && Camera.main.transform.IsChildOf(_fpc.transform) ? Camera.main.transform : _fpc.GetComponentInChildren<Camera>()?.transform;
            _fpc.enabled = false;
            Vector3 camPos = cam != null ? cam.localPosition : Vector3.zero;
            Quaternion camRot = cam != null ? cam.localRotation : Quaternion.identity;
            _cam = cam; _camPos = camPos; _camRot = camRot;
            var look = CinematicLook.I;
            if (look != null) { look.SetFocusBlur(1f); look.SetVintage(1f); }
            fx.Letterbox(true, 0.01f);
            fx.StartCoroutine(fx.FadeTo(0f, 0f));                  // our own black layer covers the screen now

            // 1) black: heartbeat + ringing ears
            _open = 0f;
            if (cam != null) { cam.localPosition = camPos + Vector3.down * 1.15f; cam.localRotation = Lying; }   // lying on the side, cheek on the sand
            for (int i = 0; i < 3; i++) { AudioLibrary.Play2D("UI/sfx_heartbeat_short", 0.9f, 0.85f, 0.9f); yield return new WaitForSeconds(1.05f); }

            // 2) slow, heavy blinks on a faded red world
            float[] open = { 0.45f, 0f, 0.7f, 0.1f, 0.85f, 0.35f, 0.92f };
            float[] secs = { 1.6f, 1.0f, 1.5f, 0.9f, 1.4f, 0.8f, 1.2f };
            for (int i = 0; i < open.Length; i++)
            {
                yield return OpenTo(open[i], secs[i]);
                if (i % 2 == 0) { AudioLibrary.Play2D("UI/sfx_heartbeat_short", 0.6f, 0.8f, 0.85f); yield return new WaitForSeconds(0.6f); }
                else yield return new WaitForSeconds(0.25f);
            }

            // 3) roll onto the stomach and crawl a little
            _breath.Play();
            Vector3 crawlPos = camPos + Vector3.down * 1.05f; Quaternion crawlRot = Quaternion.Euler(38f, 0f, 0f);
            if (cam != null)
                for (float t = 0; t < 1.4f; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / 1.4f);
                    cam.localPosition = Vector3.Lerp(camPos + Vector3.down * 1.15f, crawlPos, k);
                    cam.localRotation = Quaternion.Slerp(Lying, crawlRot, k);
                    yield return null;
                }
            var fwd = _fpc.transform.forward; fwd.y = 0f; fwd.Normalize();
            float vy = 0f;
            for (float t = 0; t < 3.2f; t += Time.deltaTime)
            {
                float pull = Mathf.Max(0f, Mathf.Sin(t * 3.4f));                       // one arm pull at a time
                if (cc != null)
                {
                    vy = cc.isGrounded ? -1f : vy - 9.81f * Time.deltaTime;
                    cc.Move((fwd * (0.75f * pull) + Vector3.up * vy) * Time.deltaTime);
                }
                if (cam != null)
                {
                    cam.localPosition = crawlPos + new Vector3(Mathf.Sin(t * 1.7f) * 0.06f, pull * 0.05f, 0f);
                    cam.localRotation = crawlRot * Quaternion.Euler(pull * -4f, Mathf.Sin(t * 1.7f) * 6f, Mathf.Sin(t * 1.7f) * 7f);
                }
                _open = 0.82f + 0.1f * Mathf.Sin(t * 1.3f);                             // eyes heavy, drifting
                yield return null;
            }

            // 4) struggle up to the feet - focus comes back, the red and the old-film look fade away
            TitleCard.Show(_p.title, _p.subtitle, 1.4f);
            if (cam != null)
                for (float t = 0; t < 3.2f; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / 3.2f);
                    float wob = (1f - k) * Mathf.Sin(t * 4.5f);
                    cam.localPosition = Vector3.Lerp(crawlPos, camPos, k) + new Vector3(wob * 0.05f, 0f, 0f);
                    cam.localRotation = Quaternion.Slerp(crawlRot, camRot, k) * Quaternion.Euler(0f, 0f, wob * 5f);
                    _open = Mathf.Lerp(0.85f, 1f, k);
                    SetRed(1f - k * 0.8f);
                    if (look != null) { look.SetFocusBlur(1f - k); look.SetVintage(1f - k * 0.7f); }
                    yield return null;
                }
            if (cam != null) { cam.localPosition = camPos; cam.localRotation = camRot; }
            _open = 1f; if (look != null) look.SetFocusBlur(0f);
            fx.Letterbox(false, 1.2f);
            _finished = true;
            _fpc.enabled = true;
            StartCoroutine(FadeOutRest());

            // 5) first words, then the memory comes back when they start walking
            string key = "arrive_" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (StoryLines.Has(key))
            {
                var l = StoryLines.Get(key);
                yield return new WaitForSeconds(0.6f);
                MadushaVoice.I.SayNow(key, l.speaker, l.text);
                yield return new WaitForSeconds(MadushaVoice.Duration(key, l.text));
            }
            if (!string.IsNullOrEmpty(_p.memory)) gameObject.AddComponent<MemoryFlash>().Arm(_p.memory, _fpc.transform);
            while (!_restDone) yield return null;
            Destroy(this);
        }

        /// <summary>Skip (hold Space) or safety net: stand up now and give control back.</summary>
        public void ForceFinish()
        {
            if (_finished) return;
            _finished = true;
            StopAllCoroutines();
            if (_cam != null) { _cam.localPosition = _camPos; _cam.localRotation = _camRot; }
            _open = 1f;
            var look = CinematicLook.I; if (look != null) { look.SetFocusBlur(0f); look.SetVintage(0f); }
            MadushaScreenFX.I.Letterbox(false, 0.6f);
            _fpc.enabled = true;
            StartCoroutine(FadeOutRest());
            StartCoroutine(AfterSkip());
        }

        IEnumerator AfterSkip()
        {
            while (!_restDone) yield return null;
            if (!string.IsNullOrEmpty(_p.memory)) gameObject.AddComponent<MemoryFlash>().Arm(_p.memory, _fpc.transform);
            Destroy(this);
        }

        IEnumerator OpenTo(float target, float seconds)
        {
            float start = _open;
            for (float t = 0; t < seconds; t += Time.deltaTime) { _open = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / seconds)); yield return null; }
            _open = target;
        }

        IEnumerator FadeOutRest()
        {
            var look = CinematicLook.I;
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                float k = t / 3f;
                SetRed(0.2f * (1f - k));
                if (look != null) look.SetVintage(0.3f * (1f - k));
                _ring.volume = Mathf.Lerp(_ring.volume, 0f, Time.deltaTime);
                _breath.volume = Mathf.Lerp(_breath.volume, 0f, Time.deltaTime);
                yield return null;
            }
            if (look != null) look.SetVintage(0f);
            _ring.Stop(); _breath.Stop();
            Destroy(_black.canvas.gameObject); _black = null;
            _restDone = true;
        }

        // ---------- overlay: red vignette + black (eyes shut) ----------
        void BuildOverlay()
        {
            var canvas = MadushaUI.MakeCanvas(transform, "AwakenOverlay", 515).transform;
            _red = Full(canvas, Color.white); _red.texture = VignetteTexture();
            _black = Full(canvas, Color.black);
            _ring = gameObject.AddComponent<AudioSource>(); _ring.clip = Tone(); _ring.loop = true; _ring.volume = 0.12f; _ring.spatialBlend = 0f; _ring.Play();
            _breath = gameObject.AddComponent<AudioSource>(); _breath.clip = BreathClip(); _breath.loop = true; _breath.volume = 0.5f; _breath.spatialBlend = 0f;
            SetRed(1f);
        }

        static RawImage Full(Transform parent, Color c)
        {
            var g = new GameObject("Layer", typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(parent, false);
            MadushaUI.Rect(g, Vector2.zero, Vector2.one);
            var im = g.GetComponent<RawImage>(); im.color = c; im.raycastTarget = false;
            return im;
        }

        void SetRed(float k) { if (_red != null) _red.color = new Color(0.45f, 0.02f, 0.02f, 0.9f * k); }

        static Texture2D VignetteTexture()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x / (n - 1f) * 2f - 1f, dy = (y / (n - 1f) * 2f - 1f) * 1.15f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, r)) * 0.85f + 0.15f;   // a light red wash everywhere, dark red edges
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        const int SR = 22050;
        static AudioClip Tone()        // ringing ears
        {
            int n = SR * 2; var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Mathf.Sin(2f * Mathf.PI * 5600f * t) * 0.25f * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.5f * t)); }
            var c = AudioClip.Create("Ringing", n, 1, SR, false); c.SetData(d, 0); return c;
        }

        static AudioClip BreathClip()  // heavy, hurt breathing (in... out...)
        {
            var r = new System.Random(9); float len = 2.6f; int n = (int)(len * SR); var d = new float[n]; float a = 0, b = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR; float w = (float)r.NextDouble() * 2f - 1f;
                a += 0.09f * (w - a); b += 0.02f * (a - b);
                float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t / 1.1f)), 2f) + (t > 1.2f ? 0.8f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * (t - 1.2f) / 1.3f)), 2f) : 0f);
                d[i] = (a - b) * 4f * env;
            }
            var c = AudioClip.Create("Breath", n, 1, SR, false); c.SetData(d, 0); return c;
        }
    }
}
