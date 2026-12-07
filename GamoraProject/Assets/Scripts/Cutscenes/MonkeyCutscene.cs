using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Cutscenes
{
    /// <summary>
    /// Multi-beat Beach Crate Monkey Ambush Cutscene:
    /// 1. Proximity foreshadowing (crate scratching & subtle rattles within 8m).
    /// 2. Violent crate rattle & tension pause on [E] interact.
    /// 3. Face-lunge ambush with 0.12s slow-mo peak, -8 HP scratch, red vignette, heartbeat,
    ///    camera FOV punch/shake, backward stumble, and wood/sand burst VFX.
    /// 4. Grounded hiss standoff with procedural limb/head/tail animation.
    /// 5. Zig-zag quadrupedal gallop with sand puffs straight toward the Jungle Entrance Gate.
    /// </summary>
    public class MonkeyCutscene : MonoBehaviour
    {
        [SerializeField] GameObject monkeyObject;
        [SerializeField] Transform spawnPoint;
        [SerializeField] Transform fleeTarget;
        [SerializeField] float jumpDuration = 0.44f;
        [SerializeField] float fleeDuration = 2.5f;
        [SerializeField] float foreshadowRadius = 8.0f;
        [SerializeField] float scratchDamage = 8f;

        bool _played;
        bool _foreshadowWobbling;
        float _nextWobbleTime;
        Quaternion _crateBaseRot;
        Vector3 _crateBasePos;
        AudioSource _scratchSource;
        Transform _playerTransform;
        Camera _activeCam;
        float _savedFov = 60f;
        bool _fovSaved;

        // Cached procedural rig parts from LowPolyMonkey.fbx
        Transform _head, _armL, _armR, _armLowL, _armLowR, _legL, _legR;
        readonly List<Transform> _tailSegs = new();
        readonly Dictionary<Transform, Quaternion> _restRot = new();
        bool _rigCached;

        public bool HasPlayed => _played;

        void Start()
        {
            _crateBasePos = transform.position;
            _crateBaseRot = transform.rotation;
            _nextWobbleTime = Time.time + Random.Range(1.0f, 2.0f);

            var scratchClip = AudioLibrary.Load("Interactions/sfx_crate_scratch_loop");
            if (scratchClip != null)
            {
                _scratchSource = gameObject.AddComponent<AudioSource>();
                _scratchSource.clip = scratchClip;
                _scratchSource.loop = true;
                _scratchSource.spatialBlend = 1f;
                _scratchSource.rolloffMode = AudioRolloffMode.Linear;
                _scratchSource.minDistance = 1.5f;
                _scratchSource.maxDistance = foreshadowRadius + 2f;
                _scratchSource.volume = 0f;
            }
        }

        void Update()
        {
            if (_played) return;

            if (_playerTransform == null)
            {
                var fpc = FindAnyObjectByType<FirstPersonController>();
                if (fpc != null) _playerTransform = fpc.transform;
                else return;
            }

            float dist = Vector3.Distance(_playerTransform.position, transform.position);
            bool inRange = dist <= foreshadowRadius;

            if (_scratchSource != null)
            {
                if (inRange)
                {
                    if (!_scratchSource.isPlaying) _scratchSource.Play();
                    float prox = 1f - Mathf.Clamp01(dist / foreshadowRadius);
                    _scratchSource.volume = Mathf.Lerp(0.12f, 0.52f, prox);
                }
                else if (_scratchSource.isPlaying)
                {
                    _scratchSource.Stop();
                }
            }

            if (inRange && !_foreshadowWobbling && Time.time >= _nextWobbleTime)
            {
                _nextWobbleTime = Time.time + Random.Range(1.7f, 3.0f);
                StartCoroutine(SubtleCrateWobble());
            }
        }

        void OnDisable()
        {
            Time.timeScale = 1f;
            if (_fovSaved && _activeCam != null)
                _activeCam.fieldOfView = _savedFov;
        }

        public void PlayCutscene()
        {
            if (_played) return;
            _played = true;
            if (_scratchSource != null && _scratchSource.isPlaying)
                _scratchSource.Stop();
            transform.position = _crateBasePos;
            transform.rotation = _crateBaseRot;
            StartCoroutine(CutsceneRoutine());
        }

        IEnumerator SubtleCrateWobble()
        {
            _foreshadowWobbling = true;
            float dur = 0.24f;
            float t = 0f;
            while (t < dur && !_played)
            {
                t += Time.deltaTime;
                float s = Mathf.Sin((t / dur) * Mathf.PI * 4f) * (1f - t / dur);
                transform.rotation = _crateBaseRot * Quaternion.Euler(s * 2.2f, 0f, s * 2.6f);
                yield return null;
            }
            if (!_played) transform.rotation = _crateBaseRot;
            _foreshadowWobbling = false;
        }

        IEnumerator CutsceneRoutine()
        {
            var player = FindAnyObjectByType<FirstPersonController>();
            var stats = FindAnyObjectByType<PlayerStats>();
            var cc = player != null ? player.GetComponent<CharacterController>() : null;
            _activeCam = Camera.main;

            if (monkeyObject == null)
                yield break;

            CacheMonkeyRig();

            if (player != null) player.enabled = false;
            if (_activeCam != null)
            {
                _savedFov = _activeCam.fieldOfView;
                _fovSaved = true;
            }

            Vector3 crateTop = spawnPoint != null ? spawnPoint.position : _crateBasePos + Vector3.up * 0.65f;
            Transform camTf = _activeCam != null ? _activeCam.transform : (player != null ? player.transform : transform);

            // ------------------------------------------------------------------
            // BEAT 1: Violent crate rattle & tension pause (0.72s)
            // ------------------------------------------------------------------
            AudioLibrary.Play2D("Interactions/sfx_crate_open_wood", 0.72f, 1.05f, 1.15f);
            float rattleDur = 0.60f;
            float t = 0f;
            while (t < rattleDur)
            {
                t += Time.deltaTime;
                float u = t / rattleDur;
                float amp = Mathf.Lerp(2.5f, 6.5f, u);
                transform.rotation = _crateBaseRot * Quaternion.Euler(
                    Mathf.Sin(t * 58f) * amp,
                    Mathf.Cos(t * 42f) * amp * 0.5f,
                    Mathf.Sin(t * 67f) * amp);
                transform.position = _crateBasePos + new Vector3(
                    Mathf.Sin(t * 70f) * 0.025f,
                    Mathf.Abs(Mathf.Sin(t * 45f)) * 0.045f,
                    Mathf.Cos(t * 63f) * 0.025f);
                AimCameraAt(player, camTf, crateTop + Vector3.up * 0.15f, Time.deltaTime * 8f);
                yield return null;
            }
            transform.position = _crateBasePos;
            transform.rotation = _crateBaseRot;
            yield return new WaitForSeconds(0.10f); // silent suspense beat

            // ------------------------------------------------------------------
            // BEAT 2: Face-lunge ambush + 0.12s slow-mo peak + -8 HP scratch
            // ------------------------------------------------------------------
            SpawnBurstParticles(crateTop, new Color(0.62f, 0.44f, 0.25f, 1f), 26, 3.8f); // wood splinters + sand
            SpawnBurstParticles(crateTop, new Color(0.86f, 0.77f, 0.58f, 0.85f), 18, 2.4f);

            monkeyObject.SetActive(true);
            monkeyObject.transform.position = crateTop;
            BeachAudioSynth.Instance?.PlayMonkeyScreech();

            Vector3 camStartPos = camTf.position;
            Vector3 toPlayer = (camStartPos - crateTop);
            Vector3 toPlayerFlat = new Vector3(toPlayer.x, 0f, toPlayer.z);
            Vector3 lungeDir = toPlayerFlat.sqrMagnitude > 0.01f ? toPlayerFlat.normalized : transform.forward;
            Vector3 facePeakPos = camStartPos - lungeDir * 0.68f + Vector3.down * 0.12f;

            // Grounded landing spot between crate and player (slightly off-center)
            Vector3 sideDir = Vector3.Cross(Vector3.up, lungeDir).normalized;
            Vector3 landXZ = crateTop + lungeDir * 1.85f + sideDir * 0.65f;
            Vector3 landPos = SampleGround(landXZ, crateTop.y - 0.55f);

            bool didScratch = false;
            float slowMoTimer = 0f;
            float lungeElapsed = 0f;

            // Part 2A: Lunge straight from crate to player's face
            float toFaceDur = jumpDuration * 0.58f;
            while (lungeElapsed < toFaceDur)
            {
                float dt = Time.unscaledDeltaTime;
                if (didScratch && slowMoTimer < 0.12f)
                {
                    slowMoTimer += dt;
                    Time.timeScale = 0.22f;
                }
                else if (Time.timeScale < 1f)
                {
                    Time.timeScale = 1f;
                }

                lungeElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(lungeElapsed / toFaceDur);
                Vector3 pos = Vector3.Lerp(crateTop, facePeakPos, Mathf.SmoothStep(0f, 1f, u));
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.55f;
                monkeyObject.transform.position = pos;
                monkeyObject.transform.rotation = Quaternion.LookRotation((camTf.position - pos).normalized) * Quaternion.Euler(Mathf.Lerp(-24f, 12f, u), 0f, 0f);
                AnimateMonkeyLunge(u);

                if (_activeCam != null)
                    _activeCam.fieldOfView = Mathf.Lerp(_savedFov, _savedFov + 11f, u);

                // Trigger scratch, red vignette, heartbeat & knockback right at peak
                if (!didScratch && u >= 0.72f)
                {
                    didScratch = true;
                    if (stats != null && stats.Health > scratchDamage + 4f)
                        stats.TakeDamage(scratchDamage);
                    AudioLibrary.Play2D("UI/sfx_heartbeat_short", 0.85f);
                    StartCoroutine(ShowScratchVignetteAndSubtitle());
                }

                AimCameraAt(player, camTf, pos + Vector3.up * 0.12f, dt * 16f);
                yield return null;
            }
            Time.timeScale = 1f;

            // Part 2B: Rebound onto sand + physical backward stumble + camera shake
            float reboundDur = jumpDuration * 0.55f;
            t = 0f;
            Vector3 camBaseLocal = camTf.localPosition;
            while (t < reboundDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / reboundDur);
                Vector3 pos = Vector3.Lerp(facePeakPos, landPos, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.5f;
                monkeyObject.transform.position = pos;
                monkeyObject.transform.rotation = Quaternion.LookRotation((camTf.position - pos).normalized) * Quaternion.Euler(Mathf.Lerp(18f, 0f, u), 0f, 0f);
                AnimateMonkeyLunge(1f - u * 0.5f);

                // Backward stumble
                if (cc != null && cc.enabled)
                    cc.Move((-lungeDir * 4.4f + Vector3.down * 4f) * Time.deltaTime * (1f - u * 0.5f));

                // Camera shake + FOV recovery
                float shake = (1f - u) * 0.08f;
                camTf.localPosition = camBaseLocal + new Vector3(
                    Random.Range(-shake, shake),
                    Random.Range(-shake, shake),
                    0f);
                if (_activeCam != null)
                    _activeCam.fieldOfView = Mathf.Lerp(_savedFov + 11f, _savedFov + 3f, u);

                AimCameraAt(player, camTf, pos + Vector3.up * 0.25f, Time.deltaTime * 12f);
                yield return null;
            }
            camTf.localPosition = camBaseLocal;
            SpawnBurstParticles(landPos + Vector3.up * 0.08f, new Color(0.86f, 0.77f, 0.58f, 0.9f), 14, 2.0f);

            // ------------------------------------------------------------------
            // BEAT 3: Grounded angry hiss standoff (0.95s)
            // ------------------------------------------------------------------
            AudioLibrary.Play2D("Jungle/sfx_monkey_hiss", 0.85f);
            float hissDur = 0.92f;
            t = 0f;
            while (t < hissDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / hissDur);
                Vector3 lookToPlayer = (camTf.position - landPos);
                lookToPlayer.y = 0f;
                Quaternion facePlayer = lookToPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookToPlayer.normalized) : monkeyObject.transform.rotation;

                float bounce = Mathf.Abs(Mathf.Sin(t * 14f)) * 0.14f;
                monkeyObject.transform.position = landPos + Vector3.up * bounce;
                monkeyObject.transform.rotation = facePlayer * Quaternion.Euler(Mathf.Sin(t * 20f) * 9f, Mathf.Sin(t * 15f) * 12f, 0f);
                AnimateMonkeyHiss(t);

                if (_activeCam != null)
                    _activeCam.fieldOfView = Mathf.Lerp(_savedFov + 3f, _savedFov, u);

                AimCameraAt(player, camTf, monkeyObject.transform.position + Vector3.up * 0.35f, Time.deltaTime * 8f);
                yield return null;
            }

            if (_activeCam != null) _activeCam.fieldOfView = _savedFov;
            if (player != null) player.enabled = true;

            // ------------------------------------------------------------------
            // BEAT 4: Zig-zag quadrupedal gallop toward the Jungle Entrance Gate
            // ------------------------------------------------------------------
            Vector3 escapeTarget = ResolveJungleEscapeTarget(landPos);
            Vector3 runVec = escapeTarget - landPos;
            runVec.y = 0f;
            Vector3 runDir = runVec.sqrMagnitude > 0.01f ? runVec.normalized : transform.forward;
            Vector3 runRight = Vector3.Cross(Vector3.up, runDir).normalized;

            float lastPuff = 0f;
            bool playedBushScramble = false;
            Vector3 prevPos = landPos;
            t = 0f;
            while (t < fleeDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / fleeDuration);
                float weave = Mathf.Sin(u * Mathf.PI * 2.5f) * 1.9f * (1f - u * 0.4f);
                Vector3 flatPos = Vector3.Lerp(landPos, escapeTarget, u) + runRight * weave;
                Vector3 grounded = SampleGround(flatPos, landPos.y);

                float hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 9f));
                Vector3 pos = grounded + Vector3.up * (hop * 0.42f);

                Vector3 moveDir = pos - prevPos;
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 0.0001f)
                    monkeyObject.transform.rotation = Quaternion.Slerp(
                        monkeyObject.transform.rotation,
                        Quaternion.LookRotation(moveDir.normalized) * Quaternion.Euler(Mathf.Sin(u * Mathf.PI * 18f) * 14f, 0f, 0f),
                        Time.deltaTime * 16f);

                monkeyObject.transform.position = pos;
                AnimateMonkeyGallop(t * 16f);
                prevPos = pos;

                if (hop < 0.15f && Time.time - lastPuff > 0.28f)
                {
                    lastPuff = Time.time;
                    SpawnBurstParticles(grounded + Vector3.up * 0.05f, new Color(0.86f, 0.77f, 0.58f, 0.75f), 7, 1.3f);
                }

                if (!playedBushScramble && u >= 0.72f)
                {
                    playedBushScramble = true;
                    AudioLibrary.PlayAtPoint("Jungle/sfx_bush_scramble", pos, 0.9f, 4f, 55f);
                }

                yield return null;
            }

            RestoreMonkeyRig();
            monkeyObject.SetActive(false);
        }

        Vector3 ResolveJungleEscapeTarget(Vector3 fallbackFrom)
        {
            var gate = FindAnyObjectByType<JungleEntranceGate>();
            if (gate != null) return gate.transform.position;
            if (fleeTarget != null) return fleeTarget.position;
            return fallbackFrom + transform.forward * 18f;
        }

        static Vector3 SampleGround(Vector3 pos, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(pos.x, pos.y + 8f, pos.z), Vector3.down, out var hit, 24f))
                return hit.point;
            return new Vector3(pos.x, fallbackY, pos.z);
        }

        static void AimCameraAt(FirstPersonController player, Transform camTf, Vector3 target, float speed)
        {
            if (player == null || camTf == null) return;
            Vector3 toTarget = target - camTf.position;
            if (toTarget.sqrMagnitude < 0.0001f) return;

            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            if (flat.sqrMagnitude > 0.0001f)
            {
                Quaternion targetYaw = Quaternion.LookRotation(flat.normalized);
                player.transform.rotation = Quaternion.Slerp(player.transform.rotation, targetYaw, Mathf.Clamp01(speed));
            }
            float desiredPitch = -Mathf.Asin(Mathf.Clamp(toTarget.normalized.y, -0.85f, 0.85f)) * Mathf.Rad2Deg;
            float curPitch = camTf.localEulerAngles.x;
            if (curPitch > 180f) curPitch -= 360f;
            float nextPitch = Mathf.Lerp(curPitch, desiredPitch, Mathf.Clamp01(speed));
            camTf.localRotation = Quaternion.Euler(nextPitch, 0f, 0f);
        }

        void CacheMonkeyRig()
        {
            if (_rigCached || monkeyObject == null) return;
            _rigCached = true;
            foreach (var tf in monkeyObject.GetComponentsInChildren<Transform>(true))
            {
                _restRot[tf] = tf.localRotation;
                switch (tf.name)
                {
                    case "Head": _head = tf; break;
                    case "ArmUpper_L": _armL = tf; break;
                    case "ArmUpper_R": _armR = tf; break;
                    case "ArmLower_L": _armLowL = tf; break;
                    case "ArmLower_R": _armLowR = tf; break;
                    case "LegUpper_L": _legL = tf; break;
                    case "LegUpper_R": _legR = tf; break;
                    default:
                        if (tf.name.StartsWith("Tail_")) _tailSegs.Add(tf);
                        break;
                }
            }
        }

        void RestoreMonkeyRig()
        {
            foreach (var kv in _restRot)
                if (kv.Key != null) kv.Key.localRotation = kv.Value;
        }

        void ApplyOffset(Transform tf, Vector3 euler)
        {
            if (tf != null && _restRot.TryGetValue(tf, out var baseRot))
                tf.localRotation = baseRot * Quaternion.Euler(euler);
        }

        void AnimateMonkeyLunge(float u)
        {
            float spread = Mathf.Sin(u * Mathf.PI);
            ApplyOffset(_armL, new Vector3(-65f * spread, 0f, 38f * spread));
            ApplyOffset(_armR, new Vector3(-65f * spread, 0f, -38f * spread));
            ApplyOffset(_armLowL, new Vector3(-25f * spread, 0f, 0f));
            ApplyOffset(_armLowR, new Vector3(-25f * spread, 0f, 0f));
            ApplyOffset(_legL, new Vector3(42f * spread, 0f, 0f));
            ApplyOffset(_legR, new Vector3(42f * spread, 0f, 0f));
            ApplyOffset(_head, new Vector3(-12f * spread, 0f, 0f));
            for (int i = 0; i < _tailSegs.Count; i++)
                ApplyOffset(_tailSegs[i], new Vector3(15f * spread, Mathf.Sin(Time.time * 24f + i) * 18f, 0f));
        }

        void AnimateMonkeyHiss(float t)
        {
            float swipe = Mathf.Sin(t * 22f);
            ApplyOffset(_head, new Vector3(Mathf.Sin(t * 18f) * 14f, Mathf.Cos(t * 14f) * 18f, 0f));
            ApplyOffset(_armL, new Vector3(-35f + swipe * 28f, 0f, 20f));
            ApplyOffset(_armR, new Vector3(-35f - swipe * 28f, 0f, -20f));
            ApplyOffset(_legL, new Vector3(-12f, 0f, 0f));
            ApplyOffset(_legR, new Vector3(-12f, 0f, 0f));
            for (int i = 0; i < _tailSegs.Count; i++)
                ApplyOffset(_tailSegs[i], new Vector3(0f, Mathf.Sin(t * 16f + i * 0.7f) * 26f, 0f));
        }

        void AnimateMonkeyGallop(float phase)
        {
            float front = Mathf.Sin(phase) * 48f;
            float hind = Mathf.Sin(phase + Mathf.PI) * 48f;
            ApplyOffset(_armL, new Vector3(front, 0f, 0f));
            ApplyOffset(_armR, new Vector3(front * 0.85f, 0f, 0f));
            ApplyOffset(_legL, new Vector3(hind, 0f, 0f));
            ApplyOffset(_legR, new Vector3(hind * 0.85f, 0f, 0f));
            ApplyOffset(_head, new Vector3(Mathf.Sin(phase) * 8f, 0f, 0f));
            for (int i = 0; i < _tailSegs.Count; i++)
                ApplyOffset(_tailSegs[i], new Vector3(Mathf.Sin(phase - i * 0.6f) * 20f, Mathf.Cos(phase * 0.6f + i) * 14f, 0f));
        }

        static void SpawnBurstParticles(Vector3 pos, Color color, int count, float speed)
        {
            var go = new GameObject("MonkeyBurstVFX");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.6f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = color;
            main.gravityModifier = 1.4f;
            main.maxParticles = count;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.28f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (sh != null)
            {
                var mat = new Material(sh);
                mat.color = color;
                rend.sharedMaterial = mat;
            }

            ps.Play();
            Destroy(go, 1.5f);
        }

        IEnumerator ShowScratchVignetteAndSubtitle()
        {
            var canvasGo = new GameObject("MonkeyScareFXCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            // Red scratch flash overlay
            var vigGo = new GameObject("ScratchFlash");
            vigGo.transform.SetParent(canvasGo.transform, false);
            var vigRt = vigGo.AddComponent<RectTransform>();
            vigRt.anchorMin = Vector2.zero; vigRt.anchorMax = Vector2.one;
            vigRt.offsetMin = Vector2.zero; vigRt.offsetMax = Vector2.zero;
            var vigImg = vigGo.AddComponent<Image>();
            vigImg.color = new Color(0.75f, 0.08f, 0.05f, 0.45f);
            vigImg.raycastTarget = false;

            // Startled subtitle banner
            var subBg = new GameObject("SubtitleBg");
            subBg.transform.SetParent(canvasGo.transform, false);
            var subRt = subBg.AddComponent<RectTransform>();
            subRt.anchorMin = subRt.anchorMax = new Vector2(0.5f, 0.16f);
            subRt.sizeDelta = new Vector2(760f, 54f);
            var bgImg = subBg.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.08f, 0.12f, 0.82f);
            bgImg.raycastTarget = false;

            var txtGo = new GameObject("SubtitleText");
            txtGo.transform.SetParent(subBg.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(16f, 4f); txtRt.offsetMax = new Vector2(-16f, -4f);
            var tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.text = "A startled monkey scratched you! Press [1] to use a Bandage — follow it toward the Jungle.";
            tmp.fontSize = 20;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = GamoraPalette.AccentAmber;
            tmp.raycastTarget = false;

            float t = 0f;
            while (t < 1.1f)
            {
                t += Time.unscaledDeltaTime;
                vigImg.color = new Color(0.75f, 0.08f, 0.05f, Mathf.Lerp(0.45f, 0f, t / 1.1f));
                yield return null;
            }
            vigImg.enabled = false;

            yield return new WaitForSeconds(2.6f);
            Destroy(canvasGo);
        }
    }
}
