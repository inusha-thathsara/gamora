using System.Collections;
using TMPro;
using UnityEngine;

namespace Gamora.Madusha
{
    /// <summary>
    /// Voice lines + cinematic subtitles. Voice files (mp3/wav/ogg made in ElevenLabs) go in
    /// Assets/Madusha/Resources/MadushaVoice/ named by key (e.g. arrive_Jungle.mp3). If a file is missing,
    /// the subtitle is still shown for a time based on its length - so the game works before the voices exist.
    /// Survives scene loads, so a line that starts while leaving a scene finishes in the next one.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class MadushaVoice : MonoBehaviour
    {
        static MadushaVoice _i;
        AudioSource _src; CanvasGroup _group; TextMeshProUGUI _speaker, _line; Coroutine _current;
        readonly System.Collections.Generic.Dictionary<AudioSource, Duck> _ducked = new(); float _duck = 1f;
        /// <summary>How quiet every other sound gets while someone speaks.</summary>
        public const float DuckTo = 0.28f;

        public static MadushaVoice I
        {
            get
            {
                if (_i != null) return _i;
                var go = new GameObject("MadushaVoice");
                DontDestroyOnLoad(go);
                _i = go.AddComponent<MadushaVoice>(); _i.Build();
                return _i;
            }
        }

        public static AudioClip Clip(string key) => string.IsNullOrEmpty(key) ? null : Resources.Load<AudioClip>("MadushaVoice/" + key);

        /// <summary>How long a line takes (voice length, or reading time if there is no voice file yet).</summary>
        public static float Duration(string key, string text)
        {
            var c = Clip(key);
            return c != null ? c.length + 0.35f : Mathf.Clamp((text ?? "").Length * 0.065f, 2.2f, 8f);
        }

        void Build()
        {
            _src = gameObject.AddComponent<AudioSource>(); _src.spatialBlend = 0f; _src.volume = 1f; _src.ignoreListenerPause = false;   // the pause menu pauses the voice too _src.priority = 0; _src.bypassReverbZones = true;
            var canvas = MadushaUI.MakeCanvas(transform, "Subtitles", 530);
            _group = canvas.gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f; _group.blocksRaycasts = false;
            var root = canvas.transform;
            MadushaUI.Band(root, new Vector2(0.12f, 0.035f), new Vector2(0.88f, 0.2f), new Color(0f, 0f, 0f, 0.7f));
            _speaker = MadushaUI.Text(root, new Vector2(0.2f, 0.145f), new Vector2(0.8f, 0.185f), 20, MadushaUI.Gold, FontStyles.Bold | FontStyles.SmallCaps);
            _speaker.characterSpacing = 10f;
            _line = MadushaUI.Text(root, new Vector2(0.17f, 0.045f), new Vector2(0.83f, 0.145f), 33, MadushaUI.Cream);
        }

        /// <summary>Plays a line and shows its subtitle. Yield it to wait until it's finished.</summary>
        public IEnumerator Say(string key, string speaker, string text)
        {
            if (_current != null) StopCoroutine(_current);
            var c = Clip(key);
            _src.Stop();
            if (c != null) { _src.clip = c; _src.Play(); }
            _speaker.text = speaker ?? ""; _line.text = text ?? "";
            float dur = Duration(key, text);
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { _group.alpha = t / 0.25f; yield return null; }
            _group.alpha = 1f;
            for (float t = 0; t < dur; )                                    // the line waits while the game is paused
            {
                if (!AudioListener.pause) { t += Time.unscaledDeltaTime; _group.alpha = 1f; } else _group.alpha = 0f;
                yield return null;
            }
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime) { _group.alpha = 1f - t / 0.4f; yield return null; }
            _group.alpha = 0f;
        }

        /// <summary>Fire and forget.</summary>
        public void SayNow(string key, string speaker, string text) => _current = StartCoroutine(Say(key, speaker, text));

        /// <summary>Plays only the voice (no subtitle), if the file exists.</summary>
        public void PlayOnly(string key) { var c = Clip(key); if (c == null) return; _src.Stop(); _src.clip = c; _src.Play(); }

        public void StopAll() { if (_current != null) StopCoroutine(_current); _src.Stop(); _group.alpha = 0f; }

        // ---------- ducking: every other sound gets quieter while a voice line plays, so it is always clear ----------
        // Runs after every other script (see DefaultExecutionOrder), so sounds whose volume is set every frame are ducked too.
        void LateUpdate()
        {
            float target = _src != null && _src.isPlaying ? DuckTo : 1f;
            if (_duck >= 1f && target >= 1f) return;
            _duck = Mathf.MoveTowards(_duck, target, Time.unscaledDeltaTime * (target < _duck ? 4f : 1.2f));
            if (target < 1f && (_ducked.Count == 0 || Time.frameCount % 15 == 0))          // pick up sounds that started during the line
                foreach (var a in FindObjectsByType<AudioSource>())
                    if (a != _src && !_ducked.ContainsKey(a)) _ducked[a] = new Duck { raw = a.volume, written = -1f };
            _dead.Clear();
            foreach (var kv in _ducked)
            {
                var a = kv.Key; if (a == null) { _dead.Add(a); continue; }
                var d = kv.Value;
                if (d.written >= 0f && Mathf.Abs(a.volume - d.written) > 0.0005f) d.raw = a.volume;   // its own script changed it
                d.written = d.raw * _duck; a.volume = d.written;
            }
            foreach (var d in _dead) _ducked.Remove(d);
            if (_duck >= 1f) { foreach (var kv in _ducked) if (kv.Key != null) kv.Key.volume = kv.Value.raw; _ducked.Clear(); }
        }
        class Duck { public float raw, written; }
        readonly System.Collections.Generic.List<AudioSource> _dead = new();

        void OnDisable() { foreach (var kv in _ducked) if (kv.Key != null) kv.Key.volume = kv.Value.raw; _ducked.Clear(); _duck = 1f; }
    }
}
