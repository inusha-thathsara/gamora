using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Cutscenes
{
    /// <summary>
    /// Controls the Timed Storm Helicopter Extraction at the Army Camp Helipad.
    /// Triggered automatically when QuestState.TowerActivated == true, or via [T] in Play Mode.
    /// </summary>
    public class HelicopterFinaleController : MonoBehaviour
    {
        [Header("Helicopter")]
        [SerializeField] GameObject helicopterRoot;
        [SerializeField] Transform mainRotorPivot;
        [SerializeField] Transform tailRotorPivot;
        [SerializeField] Transform approachStart;
        [SerializeField] Transform helipadTarget;
        [SerializeField] float descentDuration = 7.5f;

        [Header("Storm & Flares")]
        [SerializeField] ParticleSystem rainParticles;
        [SerializeField] Light[] flareLights;
        [SerializeField] ParticleSystem[] flareParticles;
        [SerializeField] float extractionCountdown = 90f;
        [SerializeField] bool allowKeyboardTestTrigger = false;

        public bool FinaleActive { get; private set; }
        public bool HelicopterLanded { get; private set; }
        public bool ExtractionFailed { get; private set; }
        public float TimeRemaining { get; private set; }

        public event Action<bool> OnFinaleStateChanged;
        public event Action<float> OnTimerUpdated;
        public event Action OnEscaped;
        public event Action OnExtractionFailed;

        HelicopterBoardTrigger _boardTrigger;
        bool _boarding;
        public event Action OnBoarding;
        float _nextLightningTime;

        void Awake()
        {
            if (helicopterRoot != null)
            {
                helicopterRoot.SetActive(false);
                _boardTrigger = helicopterRoot.GetComponentInChildren<HelicopterBoardTrigger>(true);
                if (_boardTrigger != null) _boardTrigger.SetReady(false, this);
            }
            SetFlares(false);
            if (rainParticles != null) rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void Start()
        {
            if (QuestState.TowerActivated)
            {
                var fpc = FindAnyObjectByType<FirstPersonController>();
                if (fpc != null)
                {
                    var cc = fpc.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    fpc.transform.position = new Vector3(0f, 1.15f, 41.5f);
                    fpc.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    if (cc != null) cc.enabled = true;
                }
                TriggerStormFinale();
            }
        }

        void Update()
        {
            if (allowKeyboardTestTrigger && !FinaleActive && Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
                TriggerStormFinale();

            if (!FinaleActive) return;

            if (mainRotorPivot != null)
                mainRotorPivot.Rotate(0f, 920f * Time.deltaTime, 0f, Space.Self);
            if (tailRotorPivot != null)
                tailRotorPivot.Rotate(1450f * Time.deltaTime, 0f, 0f, Space.Self);

            if (_boarding || QuestState.Escaped || ExtractionFailed) return;

            if (!HelicopterLanded)
            {
                TimeRemaining = Mathf.Max(0f, TimeRemaining - Time.deltaTime);
                OnTimerUpdated?.Invoke(TimeRemaining);
                if (TimeRemaining <= 0f)
                {
                    ExtractionFailed = true;
                    var fpc = FindAnyObjectByType<FirstPersonController>();
                    if (fpc != null) fpc.enabled = false;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    OnExtractionFailed?.Invoke();
                    return;
                }
            }

            if (Time.time >= _nextLightningTime)
            {
                _nextLightningTime = Time.time + UnityEngine.Random.Range(6f, 13f);
                StartCoroutine(LightningFlashRoutine());
            }
        }

        public void TriggerStormFinale()
        {
            if (FinaleActive) return;
            FinaleActive = true;
            QuestState.TowerActivated = true;
            TimeRemaining = extractionCountdown;
            _nextLightningTime = Time.time + 3.5f;

            // Storm atmosphere
            RenderSettings.fogColor = GamoraPalette.StormFog;
            RenderSettings.fogDensity = 0.011f;
            if (RenderSettings.sun != null)
            {
                RenderSettings.sun.intensity = 0.55f;
                RenderSettings.sun.color = GamoraPalette.CampSkyHorizon;
            }
            if (rainParticles != null) rainParticles.Play();
            SetFlares(true);

            CampAudioSynth.Instance?.SetStormActive(true, 0.7f);
            CampAudioSynth.Instance?.PlayThunder();
            OnFinaleStateChanged?.Invoke(true);

            StartCoroutine(DescendRoutine());
        }

        public bool CanBoard => HelicopterLanded && !_boarding && !ExtractionFailed && !QuestState.Escaped;

        public void BoardAndEscape()
        {
            if (!CanBoard) return;
            var passenger = FindAnyObjectByType<FirstPersonController>();
            var camera = Camera.main;
            if (passenger == null || camera == null || !camera.transform.IsChildOf(passenger.transform)) return;

            _boarding = true;
            var menus = FindAnyObjectByType<Gamora.UI.GameFlowOverlay>();
            if (menus != null) menus.enabled = false;
            if (passenger.TryGetComponent<PlayerStats>(out var stats)) stats.enabled = false;
            passenger.enabled = false;
            if (passenger.TryGetComponent<CharacterController>(out var body)) body.enabled = false;
            _boardTrigger?.SetReady(false, this);
            OnBoarding?.Invoke();
            StartCoroutine(BoardingFlight(passenger.transform, camera.transform));
        }

        IEnumerator BoardingFlight(Transform player, Transform eye)
        {
            var ship = helicopterRoot.transform;
            float side = ship.InverseTransformPoint(player.position).x >= 0f ? 1f : -1f;
            Vector3 outside = ship.TransformPoint(new Vector3(side * 2.65f, 1.75f, 0f));
            Vector3 seat = ship.TransformPoint(new Vector3(-side * 0.35f, 1.98f, 0f));
            Quaternion inward = Quaternion.LookRotation(-side * ship.right);
            Quaternion lookout = Quaternion.LookRotation(side * ship.right + 0.22f * ship.forward - 0.18f * ship.up);

            // Clear the nose or tail before moving alongside the open cabin.
            Vector3 clearance = eye.position;
            clearance += ship.right * Vector3.Dot(outside - clearance, ship.right);
            yield return MovePassenger(clearance, inward, 0.65f);
            yield return MovePassenger(outside, inward, 0.85f);
            yield return MovePassenger(seat, inward, 0.95f);
            player.SetParent(ship, true);
            yield return MovePassenger(seat, lookout, 0.95f);
            yield return TakeoffRoutine();

            QuestState.Escaped = true;
            QuestState.NotifyChanged();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            OnEscaped?.Invoke();

            IEnumerator MovePassenger(Vector3 destination, Quaternion facing, float duration)
            {
                Vector3 start = eye.position;
                Quaternion rotation = eye.rotation;
                for (float t = 0f; t < duration;)
                {
                    t += Time.deltaTime;
                    float u = Mathf.SmoothStep(0f, 1f, t / duration);
                    eye.rotation = Quaternion.Slerp(rotation, facing, u);
                    player.position += Vector3.Lerp(start, destination, u) - eye.position;
                    yield return null;
                }
            }
        }

        IEnumerator DescendRoutine()
        {
            if (helicopterRoot == null) yield break;

            Vector3 start = approachStart != null ? approachStart.position : new Vector3(0f, 30f, 65f);
            Vector3 end = helipadTarget != null ? helipadTarget.position : new Vector3(0f, 0.35f, 22f);

            helicopterRoot.SetActive(true);
            helicopterRoot.transform.position = start;
            // Nose faces local -Z in LowPolyHelicopter.fbx -> yaw ~0..20 deg faces toward South/Helipad
            helicopterRoot.transform.rotation = Quaternion.Euler(6f, -15f, 0f);
            Quaternion startRot = helicopterRoot.transform.rotation;
            Quaternion landRot = Quaternion.Euler(0f, -22f, 0f);

            float t = 0f;
            while (t < descentDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / descentDuration));
                Vector3 pos = Vector3.Lerp(start, end, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 1.5f;
                helicopterRoot.transform.position = pos;
                helicopterRoot.transform.rotation = Quaternion.Slerp(startRot, landRot, u);
                yield return null;
            }

            helicopterRoot.transform.position = end;
            helicopterRoot.transform.rotation = landRot;
            HelicopterLanded = true;
            if (_boardTrigger != null) _boardTrigger.SetReady(true, this);
        }

        IEnumerator TakeoffRoutine()
        {
            if (helicopterRoot == null) yield break;
            Vector3 start = helicopterRoot.transform.position;
            Vector3 end = start + new Vector3(-20f, 35f, -45f);
            float t = 0f;
            while (t < 6f)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / 6f);
                float climb = Mathf.SmoothStep(0f, 1f, u);
                float forward = u * u;
                helicopterRoot.transform.position = start + Vector3.Scale(end - start, new Vector3(forward, climb, forward));
                helicopterRoot.transform.rotation = Quaternion.Euler(5f * climb, -22f - 14f * climb, 4f * Mathf.Sin(u * Mathf.PI));
                yield return null;
            }
        }

        IEnumerator LightningFlashRoutine()
        {
            if (RenderSettings.sun == null) yield break;
            float baseInt = RenderSettings.sun.intensity;
            RenderSettings.sun.intensity = 2.8f;
            yield return new WaitForSeconds(0.08f);
            RenderSettings.sun.intensity = baseInt;
            yield return new WaitForSeconds(0.07f);
            RenderSettings.sun.intensity = 2.1f;
            yield return new WaitForSeconds(0.06f);
            RenderSettings.sun.intensity = baseInt;
            CampAudioSynth.Instance?.PlayThunder();
        }

        void SetFlares(bool active)
        {
            if (flareLights != null)
            {
                foreach (var l in flareLights)
                    if (l != null) l.enabled = active;
            }
            if (flareParticles != null)
            {
                foreach (var ps in flareParticles)
                {
                    if (ps == null) continue;
                    if (active) ps.Play();
                    else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }
    }

    public class HelicopterBoardTrigger : MonoBehaviour, IInteractable
    {
        HelicopterFinaleController _controller;
        bool _ready;

        public string PromptText => _ready ? "Board Rescue Helicopter — Escape Island" : "Helicopter Descending...";

        public void SetReady(bool ready, HelicopterFinaleController controller)
        {
            _ready = ready;
            _controller = controller;
        }

        public void Interact(GameObject interactor)
        {
            if (_ready && _controller != null)
                _controller.BoardAndEscape();
        }
    }
}
