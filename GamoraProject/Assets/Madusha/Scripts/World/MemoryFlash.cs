using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Gamora.Core;

namespace Gamora.Madusha
{
    /// <summary>
    /// After waking up: the moment the player starts walking, the memory of what happened flashes back -
    /// a white flash and a jolt, the colour drains out, ringing, and the memory fragments type themselves on screen.
    /// </summary>
    public class MemoryFlash : MonoBehaviour
    {
        string[] _lines; Transform _player; Vector3 _start; float _walking; bool _armed;

        public void Arm(string memory, Transform player)
        {
            _lines = memory.Replace("\r", "").Split('\n');
            _player = player; _start = player.position; _armed = true;
        }

        void Update()
        {
            if (!_armed || _player == null || Time.timeScale <= 0f) return;
            var kb = Keyboard.current;
            bool keys = kb != null && (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed);
            if (keys) _walking += Time.deltaTime;
            if (_walking > 0.6f || (_player.position - _start).sqrMagnitude > 2.5f * 2.5f)
            {
                _armed = false;
                StartCoroutine(Play());
            }
        }

        IEnumerator Play()
        {
            var fx = MadushaScreenFX.I;
            var canvas = MadushaUI.MakeCanvas(transform, "Memory", 518).transform;
            var group = canvas.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false;
            var flash = new GameObject("Flash", typeof(RectTransform), typeof(Image)); flash.transform.SetParent(canvas, false);
            MadushaUI.Rect(flash, Vector2.zero, Vector2.one);
            var fi = flash.GetComponent<Image>(); fi.color = new Color(1f, 0.97f, 0.92f, 0f); fi.raycastTarget = false;
            MadushaUI.Band(canvas, new Vector2(0.18f, 0.3f), new Vector2(0.82f, 0.52f), new Color(0f, 0f, 0f, 0.5f));
            var text = MadushaUI.Text(canvas, new Vector2(0.2f, 0.31f), new Vector2(0.8f, 0.51f), 30, MadushaUI.Cream, FontStyles.Italic);
            text.text = "";

            AudioLibrary.Play2D("UI/sfx_heartbeat_short", 1f, 0.75f, 0.8f);
            string vkey = "memory_" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            var vclip = MadushaVoice.Clip(vkey);
            if (vclip != null) MadushaVoice.I.PlayOnly(vkey);                               // the voice of the memory (the text is typed on screen)
            var cam = Camera.main != null ? Camera.main.transform : null;
            Vector3 camPos = cam != null ? cam.localPosition : Vector3.zero;
            var look = CinematicLook.I;
            // white flash + jolt
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.5f;
                fi.color = new Color(1f, 0.9f, 0.75f, 0.45f * k);
                if (cam != null) cam.localPosition = camPos + Random.insideUnitSphere * 0.06f * k;
                if (look != null) look.SetMemory(Mathf.Min(1f, t / 0.2f));
                yield return null;
            }
            if (cam != null) cam.localPosition = camPos;
            fi.color = new Color(0, 0, 0, 0);

            // the memory, typed out one fragment at a time
            var shown = "";
            foreach (var raw in _lines)
            {
                var line = raw.Trim(); if (line.Length == 0) continue;
                for (int i = 1; i <= line.Length; i++)
                {
                    text.text = shown + line.Substring(0, i);
                    yield return new WaitForSeconds(0.035f);
                }
                shown += line + "\n";
                yield return new WaitForSeconds(0.55f);
            }
            yield return new WaitForSeconds(1.6f);
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                group.alpha = 1f - t / 1.5f;
                if (look != null) look.SetMemory(1f - t / 1.5f);
                yield return null;
            }
            if (look != null) look.SetMemory(0f);
            Destroy(canvas.gameObject);
            Destroy(this);
        }
    }
}
