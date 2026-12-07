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
        [SerializeField] float fleeDuration = 4.2f;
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

        // Runtime hierarchical pivot rig built from LowPolyMonkey.fbx flat parts
        Transform _bodyPivot, _headPivot;
        Transform _shoulderL, _shoulderR, _elbowL, _elbowR;
        Transform _hipL, _hipR, _kneeL, _kneeR;
        readonly List<Transform> _tailPivots = new();
        readonly Dictionary<Transform, Quaternion> _restRot = new();
        Vector3 _bodyBaseScale = Vector3.one;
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
            // BEAT 3: Grounded angry hiss standoff + glance & coil toward forest
            // ------------------------------------------------------------------
            AudioLibrary.Play2D("Jungle/sfx_monkey_hiss", 0.85f);
            Vector3 gateTarget = ResolveJungleEntrancePos(landPos);
            Vector3 toForest = gateTarget - landPos;
            toForest.y = 0f;
            Quaternion forestRot = toForest.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toForest.normalized) : monkeyObject.transform.rotation;

            float hissDur = 1.05f;
            t = 0f;
            while (t < hissDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / hissDur);
                Vector3 lookToPlayer = (camTf.position - landPos);
                lookToPlayer.y = 0f;
                Quaternion facePlayer = lookToPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookToPlayer.normalized) : monkeyObject.transform.rotation;

                float bounce = u < 0.72f ? Mathf.Abs(Mathf.Sin(t * 14f)) * 0.14f : 0f;
                monkeyObject.transform.position = landPos + Vector3.up * bounce;

                if (u < 0.72f)
                    monkeyObject.transform.rotation = facePlayer * Quaternion.Euler(Mathf.Sin(t * 20f) * 9f, Mathf.Sin(t * 15f) * 12f, 0f);
                else
                    monkeyObject.transform.rotation = Quaternion.Slerp(facePlayer, forestRot, (u - 0.72f) / 0.28f);

                AnimateMonkeyHiss(t, u);

                if (_activeCam != null)
                    _activeCam.fieldOfView = Mathf.Lerp(_savedFov + 3f, _savedFov, u);

                AimCameraAt(player, camTf, monkeyObject.transform.position + Vector3.up * 0.35f, Time.deltaTime * 8f);
                yield return null;
            }

            if (_activeCam != null) _activeCam.fieldOfView = _savedFov;
            if (player != null) player.enabled = true;

            // ------------------------------------------------------------------
            // BEAT 4: Bounding gallop -> treeline vault + leaf VFX -> 24m deep forest
            // ------------------------------------------------------------------
            Vector3 forestDir = toForest.sqrMagnitude > 0.01f ? toForest.normalized : transform.forward;
            Vector3 forestRight = Vector3.Cross(Vector3.up, forestDir).normalized;
            Vector3 deepForestTarget = gateTarget + forestDir * 24f + forestRight * 4.5f;

            float lastPuff = 0f;
            bool enteredCanopy = false;
            Vector3 prevPos = landPos;
            t = 0f;
            while (t < fleeDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / fleeDuration);

                // Two-stage path: beach sand -> JungleEntranceGate (u <= 0.58) -> deep into dense canopy (u > 0.58)
                Vector3 pathPos;
                if (u <= 0.58f)
                {
                    float s = u / 0.58f;
                    float weave = Mathf.Sin(s * Mathf.PI * 2f) * 1.8f * (1f - s * 0.35f);
                    pathPos = Vector3.Lerp(landPos, gateTarget, s) + forestRight * weave;
                }
                else
                {
                    float s = (u - 0.58f) / 0.42f;
                    float weave = Mathf.Sin(s * Mathf.PI * 1.5f) * 1.6f;
                    pathPos = Vector3.Lerp(gateTarget, deepForestTarget, s) + forestRight * weave;
                }

                Vector3 grounded = SampleGround(pathPos, landPos.y);
                float hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 13f));
                float vaultBoost = (u >= 0.55f && u <= 0.68f)
                    ? Mathf.Sin(((u - 0.55f) / 0.13f) * Mathf.PI) * 1.05f
                    : 0f;
                float sinkIntoBrush = u > 0.90f ? -((u - 0.90f) / 0.10f) * 0.45f : 0f;

                Vector3 pos = grounded + Vector3.up * (hop * 0.46f + vaultBoost + sinkIntoBrush);

                Vector3 moveDir = pos - prevPos;
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 0.0001f)
                    monkeyObject.transform.rotation = Quaternion.Slerp(
                        monkeyObject.transform.rotation,
                        Quaternion.LookRotation(moveDir.normalized) * Quaternion.Euler(Mathf.Sin(u * Mathf.PI * 26f) * 18f, 0f, 0f),
                        Time.deltaTime * 18f);

                monkeyObject.transform.position = pos;
                AnimateMonkeyGallop(t * 17f);
                prevPos = pos;

                if (u < 0.58f && hop < 0.15f && Time.time - lastPuff > 0.26f)
                {
                    lastPuff = Time.time;
                    SpawnBurstParticles(grounded + Vector3.up * 0.05f, new Color(0.86f, 0.77f, 0.58f, 0.78f), 8, 1.4f);
                }

                if (!enteredCanopy && u >= 0.56f)
                {
                    enteredCanopy = true;
                    SpawnBurstParticles(grounded + Vector3.up * 0.7f, new Color(0.18f, 0.48f, 0.16f, 0.95f), 26, 3.6f);
                    SpawnBurstParticles(grounded + Vector3.up * 0.9f, new Color(0.32f, 0.58f, 0.20f, 0.9f), 18, 2.8f);
                    AudioLibrary.PlayAtPoint("Jungle/sfx_bush_scramble", pos, 0.95f, 5f, 65f);
                    StartCoroutine(RustleNearbyFoliage(grounded, 5.5f));
                }

                yield return null;
            }

            RestoreMonkeyRig();
            monkeyObject.SetActive(false);
        }

        Vector3 ResolveJungleEntrancePos(Vector3 fallbackFrom)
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

            var parts = new Dictionary<string, Transform>();
            foreach (var tf in monkeyObject.GetComponentsInChildren<Transform>(true))
                if (tf != monkeyObject.transform) parts[tf.name] = tf;

            // Build anatomical pivots around each limb/head/tail bounds because FBX exports flat origin-at-feet meshes
            Vector3 center = BoundsCenter(parts.GetValueOrDefault("Torso"), monkeyObject.transform.position + Vector3.up * 0.36f);
            _bodyPivot = MakePivot("BodyPivot", monkeyObject.transform, center);
            _bodyBaseScale = _bodyPivot.localScale;
            ReparentIfPresent(parts, _bodyPivot, "Torso", "Belly");

            Vector3 headBase = BoundsBottomBack(parts.GetValueOrDefault("Head"), center + Vector3.up * 0.14f);
            _headPivot = MakePivot("HeadPivot", _bodyPivot, headBase);
            ReparentIfPresent(parts, _headPivot, "Head", "Muzzle", "Ear_L", "Ear_R", "Eye_L", "Eye_R");

            BuildLimbChain(parts, _bodyPivot, "ShoulderPivot_L", "ElbowPivot_L", "ArmUpper_L", "ArmLower_L", "Hand_L", out _shoulderL, out _elbowL);
            BuildLimbChain(parts, _bodyPivot, "ShoulderPivot_R", "ElbowPivot_R", "ArmUpper_R", "ArmLower_R", "Hand_R", out _shoulderR, out _elbowR);
            BuildLimbChain(parts, _bodyPivot, "HipPivot_L", "KneePivot_L", "LegUpper_L", "LegLower_L", "Foot_L", out _hipL, out _kneeL);
            BuildLimbChain(parts, _bodyPivot, "HipPivot_R", "KneePivot_R", "LegUpper_R", "LegLower_R", "Foot_R", out _hipR, out _kneeR);

            Transform tailParent = _bodyPivot;
            for (int i = 0; i < 5; i++)
            {
                if (!parts.TryGetValue($"Tail_{i}", out var seg)) continue;
                Vector3 tailJoint = BoundsBottomBack(seg, seg.position);
                var pivot = MakePivot($"TailPivot_{i}", tailParent, tailJoint);
                seg.SetParent(pivot, true);
                _tailPivots.Add(pivot);
                tailParent = pivot;
            }
        }

        void BuildLimbChain(Dictionary<string, Transform> parts, Transform body, string topPivotName, string midPivotName,
            string upperName, string lowerName, string endName, out Transform topPivot, out Transform midPivot)
        {
            parts.TryGetValue(upperName, out var upper);
            parts.TryGetValue(lowerName, out var lower);
            parts.TryGetValue(endName, out var end);

            Vector3 topPos = BoundsTop(upper, body.position);
            topPivot = MakePivot(topPivotName, body, topPos);
            if (upper != null) upper.SetParent(topPivot, true);

            Vector3 midPos = BoundsTop(lower, topPos + Vector3.down * 0.15f);
            midPivot = MakePivot(midPivotName, topPivot, midPos);
            if (lower != null) lower.SetParent(midPivot, true);
            if (end != null) end.SetParent(midPivot, true);
        }

        Transform MakePivot(string name, Transform parent, Vector3 worldPos)
        {
            var go = new GameObject(name);
            go.transform.position = worldPos;
            go.transform.rotation = monkeyObject.transform.rotation;
            go.transform.SetParent(parent, true);
            _restRot[go.transform] = go.transform.localRotation;
            return go.transform;
        }

        static void ReparentIfPresent(Dictionary<string, Transform> parts, Transform targetParent, params string[] names)
        {
            foreach (var n in names)
                if (parts.TryGetValue(n, out var tf)) tf.SetParent(targetParent, true);
        }

        static Vector3 BoundsCenter(Transform tf, Vector3 fallback)
        {
            var r = tf != null ? tf.GetComponent<Renderer>() : null;
            return r != null ? r.bounds.center : fallback;
        }

        static Vector3 BoundsTop(Transform tf, Vector3 fallback)
        {
            var r = tf != null ? tf.GetComponent<Renderer>() : null;
            return r != null ? new Vector3(r.bounds.center.x, r.bounds.max.y - 0.02f, r.bounds.center.z) : fallback;
        }

        static Vector3 BoundsBottomBack(Transform tf, Vector3 fallback)
        {
            var r = tf != null ? tf.GetComponent<Renderer>() : null;
            return r != null ? new Vector3(r.bounds.center.x, r.bounds.min.y + 0.02f, r.bounds.center.z) : fallback;
        }

        void RestoreMonkeyRig()
        {
            foreach (var kv in _restRot)
                if (kv.Key != null) kv.Key.localRotation = kv.Value;
            if (_bodyPivot != null) _bodyPivot.localScale = _bodyBaseScale;
        }

        void ApplyOffset(Transform tf, Vector3 euler)
        {
            if (tf != null && _restRot.TryGetValue(tf, out var baseRot))
                tf.localRotation = baseRot * Quaternion.Euler(euler);
        }

        void AnimateMonkeyLunge(float u)
        {
            float spread = Mathf.Sin(u * Mathf.PI);
            if (_bodyPivot != null)
                _bodyPivot.localScale = new Vector3(_bodyBaseScale.x * (1f - 0.08f * spread), _bodyBaseScale.y * (1f - 0.05f * spread), _bodyBaseScale.z * (1f + 0.14f * spread));
            ApplyOffset(_bodyPivot, new Vector3(-16f * spread, 0f, 0f));
            ApplyOffset(_shoulderL, new Vector3(-78f * spread, 0f, 34f * spread));
            ApplyOffset(_shoulderR, new Vector3(-78f * spread, 0f, -34f * spread));
            ApplyOffset(_elbowL, new Vector3(-35f * spread, 0f, 0f));
            ApplyOffset(_elbowR, new Vector3(-35f * spread, 0f, 0f));
            ApplyOffset(_hipL, new Vector3(48f * spread, 0f, 0f));
            ApplyOffset(_hipR, new Vector3(48f * spread, 0f, 0f));
            ApplyOffset(_kneeL, new Vector3(32f * spread, 0f, 0f));
            ApplyOffset(_kneeR, new Vector3(32f * spread, 0f, 0f));
            ApplyOffset(_headPivot, new Vector3(-18f * spread, 0f, 0f));
            for (int i = 0; i < _tailPivots.Count; i++)
                ApplyOffset(_tailPivots[i], new Vector3(14f * spread, Mathf.Sin(Time.time * 26f + i * 0.8f) * 22f, 0f));
        }

        void AnimateMonkeyHiss(float t, float u)
        {
            if (u >= 0.72f)
            {
                // Coil crouch down and glance toward the Jungle before bolting
                float c = (u - 0.72f) / 0.28f;
                if (_bodyPivot != null)
                    _bodyPivot.localScale = new Vector3(_bodyBaseScale.x * (1f + 0.14f * c), _bodyBaseScale.y * (1f - 0.22f * c), _bodyBaseScale.z * (1f + 0.08f * c));
                ApplyOffset(_bodyPivot, new Vector3(18f * c, 0f, 0f));
                ApplyOffset(_headPivot, new Vector3(-14f * c, 28f * (1f - c), 0f));
                ApplyOffset(_shoulderL, new Vector3(-28f * c, 0f, 12f));
                ApplyOffset(_shoulderR, new Vector3(-28f * c, 0f, -12f));
                ApplyOffset(_hipL, new Vector3(-36f * c, 0f, 0f));
                ApplyOffset(_hipR, new Vector3(-36f * c, 0f, 0f));
                ApplyOffset(_kneeL, new Vector3(42f * c, 0f, 0f));
                ApplyOffset(_kneeR, new Vector3(42f * c, 0f, 0f));
                return;
            }

            float swipe = Mathf.Sin(t * 22f);
            if (_bodyPivot != null)
                _bodyPivot.localScale = new Vector3(_bodyBaseScale.x * 1.06f, _bodyBaseScale.y * 0.90f, _bodyBaseScale.z);
            ApplyOffset(_bodyPivot, new Vector3(12f + Mathf.Sin(t * 16f) * 6f, 0f, 0f));
            ApplyOffset(_headPivot, new Vector3(Mathf.Sin(t * 18f) * 14f, Mathf.Cos(t * 15f) * 24f, 0f));
            ApplyOffset(_shoulderL, new Vector3(-48f + swipe * 34f, 0f, 22f));
            ApplyOffset(_shoulderR, new Vector3(-48f - swipe * 34f, 0f, -22f));
            ApplyOffset(_elbowL, new Vector3(-42f, 0f, 0f));
            ApplyOffset(_elbowR, new Vector3(-42f, 0f, 0f));
            ApplyOffset(_hipL, new Vector3(-22f, 0f, 0f));
            ApplyOffset(_hipR, new Vector3(-22f, 0f, 0f));
            for (int i = 0; i < _tailPivots.Count; i++)
                ApplyOffset(_tailPivots[i], new Vector3(8f, Mathf.Sin(t * 18f + i * 0.7f) * 28f, 0f));
        }

        void AnimateMonkeyGallop(float phase)
        {
            float front = Mathf.Sin(phase);
            float hind = Mathf.Sin(phase + Mathf.PI * 0.85f);
            float arch = Mathf.Cos(phase);
            if (_bodyPivot != null)
                _bodyPivot.localScale = new Vector3(_bodyBaseScale.x, _bodyBaseScale.y * (1f - arch * 0.08f), _bodyBaseScale.z * (1f + arch * 0.12f));

            ApplyOffset(_bodyPivot, new Vector3(arch * 20f, 0f, 0f));
            ApplyOffset(_headPivot, new Vector3(-arch * 12f, Mathf.Sin(phase * 0.5f) * 8f, 0f));
            ApplyOffset(_shoulderL, new Vector3(front * 55f, 0f, 0f));
            ApplyOffset(_shoulderR, new Vector3(Mathf.Sin(phase + 0.35f) * 55f, 0f, 0f));
            ApplyOffset(_elbowL, new Vector3(Mathf.Max(0f, -front) * -45f, 0f, 0f));
            ApplyOffset(_elbowR, new Vector3(Mathf.Max(0f, -Mathf.Sin(phase + 0.35f)) * -45f, 0f, 0f));
            ApplyOffset(_hipL, new Vector3(hind * 55f, 0f, 0f));
            ApplyOffset(_hipR, new Vector3(Mathf.Sin(phase + Mathf.PI + 0.3f) * 55f, 0f, 0f));
            ApplyOffset(_kneeL, new Vector3(Mathf.Max(0f, hind) * 42f, 0f, 0f));
            ApplyOffset(_kneeR, new Vector3(Mathf.Max(0f, Mathf.Sin(phase + Mathf.PI + 0.3f)) * 42f, 0f, 0f));
            for (int i = 0; i < _tailPivots.Count; i++)
                ApplyOffset(_tailPivots[i], new Vector3(Mathf.Sin(phase - i * 0.7f) * 22f, Mathf.Cos(phase * 0.6f + i * 0.6f) * 16f, 0f));
        }

        IEnumerator RustleNearbyFoliage(Vector3 center, float radius)
        {
            var targets = new List<(Transform tf, Quaternion baseRot, float seed)>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (t == null) continue;
                string n = t.name;
                if ((n.Contains("Palm") || n.Contains("Fern")) && Vector3.Distance(t.position, center) <= radius)
                    targets.Add((t, t.localRotation, Random.Range(0f, 6.28f)));
            }
            float dur = 1.2f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float decay = 1f - Mathf.Clamp01(elapsed / dur);
                foreach (var (tf, baseRot, seed) in targets)
                {
                    if (tf == null) continue;
                    float sway = Mathf.Sin(elapsed * 22f + seed) * 6.5f * decay;
                    tf.localRotation = baseRot * Quaternion.Euler(sway, 0f, sway * 0.8f);
                }
                yield return null;
            }
            foreach (var (tf, baseRot, _) in targets)
                if (tf != null) tf.localRotation = baseRot;
        }

        static void SpawnBurstParticles(Vector3 pos, Color color, int count, float speed)
        {
            var go = new GameObject("MonkeyBurstVFX");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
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
