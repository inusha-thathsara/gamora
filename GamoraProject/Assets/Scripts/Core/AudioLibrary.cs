using System.Collections.Generic;
using UnityEngine;

namespace Gamora.Core
{
    /// <summary>
    /// Central cache and playback helper for realistic audio clips under Resources/Audio/.
    /// Provides randomized pitch/variant one-shots and a shared 2D SFX source for UI and player Foley.
    /// </summary>
    public static class AudioLibrary
    {
        static readonly Dictionary<string, AudioClip> Cache = new();
        static AudioSource _shared2D;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            _shared2D = null;
        }

        public static AudioClip Load(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return null;
            if (Cache.TryGetValue(relativePath, out var cached)) return cached;

            var clip = Resources.Load<AudioClip>("Audio/" + relativePath);
            Cache[relativePath] = clip;
            return clip;
        }

        public static AudioClip[] LoadVariants(params string[] relativePaths)
        {
            var list = new List<AudioClip>(relativePaths.Length);
            foreach (var p in relativePaths)
            {
                var c = Load(p);
                if (c != null) list.Add(c);
            }
            return list.ToArray();
        }

        public static void PlayOneShot(AudioSource src, AudioClip clip, float volume = 1f, float pitchMin = 1f, float pitchMax = 1f)
        {
            if (src == null || clip == null) return;
            src.pitch = Mathf.Approximately(pitchMin, pitchMax) ? pitchMin : Random.Range(pitchMin, pitchMax);
            src.PlayOneShot(clip, volume);
        }

        public static void PlayRandom(AudioSource src, AudioClip[] clips, float volume = 1f, float pitchMin = 0.92f, float pitchMax = 1.08f, AudioClip fallback = null)
        {
            if (src == null) return;
            AudioClip chosen = (clips != null && clips.Length > 0)
                ? clips[Random.Range(0, clips.Length)]
                : fallback;
            if (chosen == null) return;
            PlayOneShot(src, chosen, volume, pitchMin, pitchMax);
        }

        public static void Play2D(string relativePath, float volume = 0.75f, float pitchMin = 0.96f, float pitchMax = 1.04f)
        {
            var clip = Load(relativePath);
            if (clip == null) return;
            if (_shared2D == null)
            {
                var go = new GameObject("Gamora_Audio2D");
                Object.DontDestroyOnLoad(go);
                _shared2D = go.AddComponent<AudioSource>();
                _shared2D.spatialBlend = 0f;
            }
            PlayOneShot(_shared2D, clip, volume, pitchMin, pitchMax);
        }

        public static void PlayAtPoint(string relativePath, Vector3 pos, float volume = 0.85f, float minDist = 2f, float maxDist = 45f)
        {
            var clip = Load(relativePath);
            if (clip == null) return;
            var go = new GameObject("Audio3D_" + relativePath);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDist;
            s.maxDistance = maxDist;
            s.volume = volume;
            s.pitch = Random.Range(0.92f, 1.08f);
            s.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.5f, s.pitch) + 0.15f);
        }
    }
}
