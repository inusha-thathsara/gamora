using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Gamora.Core;

namespace Gamora.Player
{
    /// <summary>
    /// First-person movement, sprint, jump, and mouse look using the Unity Input System.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] float walkSpeed = 4.5f;
        [SerializeField] float sprintSpeed = 7.5f;
        [SerializeField] float sprintStaminaCostPerSec = 18f;
        [SerializeField] float jumpHeight = 1.2f;
        [SerializeField] float gravity = -19.6f;

        [Header("Look")]
        [SerializeField] Transform cameraPivot;
        [SerializeField] float mouseSensitivity = 0.15f;
        [SerializeField] float maxLookAngle = 85f;

        [Header("Footsteps")]
        [SerializeField] AudioClip footstepClip;
        [SerializeField] float walkStepInterval = 0.52f;
        [SerializeField] float sprintStepInterval = 0.34f;
        [SerializeField] [Range(0f, 1f)] float footstepVolume = 0.45f;

        CharacterController _cc;
        PlayerStats _stats;
        AudioSource _footstepSource;
        AudioClip _proceduralFootstepClip;
        AudioClip[] _sandSteps, _dirtSteps, _woodSteps, _stoneSteps, _concreteSteps;
        bool _useLoopingFootsteps;
        float _verticalVelocity;
        float _pitch;
        float _stepTimer;

        struct MapBounds
        {
            public float MinX, MaxX, MinZ, MaxZ, MinY;
        }

        MapBounds _mapBounds;
        bool _hasMapBounds;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.stepOffset = Mathf.Max(_cc.stepOffset, 0.7f);
            _cc.slopeLimit = Mathf.Max(_cc.slopeLimit, 75f);
            _stats = GetComponent<PlayerStats>();
            if (cameraPivot == null && Camera.main != null)
                cameraPivot = Camera.main.transform;

            if (cameraPivot != null && cameraPivot.IsChildOf(transform) && cameraPivot.GetComponent<FirstPersonHands>() == null)
                cameraPivot.gameObject.AddComponent<FirstPersonHands>();

            InitFootstepAudio();
            InitMapBounds();
            SetupWalkableBridgeAndBounds();
            SnapSpawnToGround();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (_stats != null && _stats.IsDead) return;
            HandleLook();
            HandleMove();
        }

        void HandleLook()
        {
            if (Mouse.current == null || cameraPivot == null) return;
            Vector2 delta = Mouse.current.delta.ReadValue() * mouseSensitivity;
            transform.Rotate(Vector3.up * delta.x);

            _pitch = Mathf.Clamp(_pitch - delta.y, -maxLookAngle, maxLookAngle);
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        void HandleMove()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float z = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            Vector3 input = (transform.right * x + transform.forward * z).normalized;

            bool wantsSprint = (kb.leftShiftKey.isPressed || kb.mKey.isPressed) && input.sqrMagnitude > 0.01f;
            bool isSprinting = wantsSprint && (_stats == null || (_stats.CanSprint && _stats.TryDrainStamina(sprintStaminaCostPerSec * Time.deltaTime)));

            float speed = isSprinting ? sprintSpeed : walkSpeed;

            if (_cc.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;

            if (_cc.isGrounded && kb.spaceKey.wasPressedThisFrame)
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = input * speed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);

            CheckOutOfBoundsDeath();

            UpdateFootsteps(input.sqrMagnitude > 0.01f, isSprinting);
        }

        void UpdateFootsteps(bool isMoving, bool isSprinting)
        {
            if (_footstepSource == null) return;

            bool shouldPlay = _cc.isGrounded && isMoving;
            if (_useLoopingFootsteps)
            {
                _footstepSource.pitch = isSprinting ? 1.35f : 1.0f;
                _footstepSource.volume = footstepVolume * (isSprinting ? 1.15f : 0.9f);
                if (shouldPlay && !_footstepSource.isPlaying)
                    _footstepSource.Play();
                else if (!shouldPlay && _footstepSource.isPlaying)
                    _footstepSource.Pause();
                return;
            }

            if (!shouldPlay)
            {
                _stepTimer = 0.08f;
                return;
            }

            _stepTimer -= Time.deltaTime;
            if (_stepTimer > 0f) return;

            _stepTimer = isSprinting ? sprintStepInterval : walkStepInterval;
            AudioClip[] surface = GetSurfaceFootsteps();
            if (surface != null && surface.Length > 0)
            {
                AudioLibrary.PlayRandom(_footstepSource, surface, footstepVolume * (isSprinting ? 1.1f : 0.85f), 0.92f, 1.08f);
                return;
            }

            AudioClip clip = footstepClip != null ? footstepClip : _proceduralFootstepClip;
            if (clip != null)
            {
                _footstepSource.pitch = Random.Range(0.88f, 1.12f);
                _footstepSource.PlayOneShot(clip, footstepVolume * (isSprinting ? 1.15f : 0.85f));
            }
        }

        AudioClip[] GetSurfaceFootsteps()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out var hit, 2.2f))
            {
                string hitName = hit.collider.name;
                if (hitName.IndexOf("Bridge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    hitName.IndexOf("Wood", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    hitName.IndexOf("Plank", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return _woodSteps;
                if (hitName.IndexOf("Cave", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    hitName.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return _stoneSteps;
            }
            string scene = SceneManager.GetActiveScene().name;
            if (scene == "Beach") return _sandSteps;
            if (scene == "Jungle") return _dirtSteps;
            if (scene == "ArmyCamp" || scene == "TowerSite") return _concreteSteps;
            return _dirtSteps;
        }

        void InitFootstepAudio()
        {
            _footstepSource = gameObject.AddComponent<AudioSource>();
            _footstepSource.spatialBlend = 0f;
            _footstepSource.playOnAwake = false;

            _sandSteps = AudioLibrary.LoadVariants("Footsteps/step_sand_01", "Footsteps/step_sand_02");
            _dirtSteps = AudioLibrary.LoadVariants("Footsteps/step_dirt_leaves_01", "Footsteps/step_dirt_leaves_02");
            _woodSteps = AudioLibrary.LoadVariants("Footsteps/step_wood_bridge_01", "Footsteps/step_wood_bridge_02");
            _stoneSteps = AudioLibrary.LoadVariants("Footsteps/step_stone_cave_01", "Footsteps/step_stone_cave_02");
            _concreteSteps = AudioLibrary.LoadVariants("Footsteps/step_concrete_01", "Footsteps/step_concrete_02");

            if (_sandSteps.Length > 0 || _dirtSteps.Length > 0 || _woodSteps.Length > 0)
                return;

            if (footstepClip == null)
                footstepClip = Resources.Load<AudioClip>("Audio/Footsteps")
                    ?? Resources.Load<AudioClip>("Audio/foot_Steps_sound");

            if (footstepClip != null)
            {
                _useLoopingFootsteps = footstepClip.length >= 0.8f;
                if (_useLoopingFootsteps)
                {
                    _footstepSource.clip = footstepClip;
                    _footstepSource.loop = true;
                }
                return;
            }

            const int sampleRate = 22050;
            const float duration = 0.09f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(409);
            float brown = 0f;

            for (int i = 0; i < samples; i++)
            {
                float u = (float)i / samples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.82f + white * 0.35f, -1f, 1f);
                float thump = Mathf.Sin(u * Mathf.Lerp(95f, 42f, u) * Mathf.PI * 2f * duration);
                float env = Mathf.Pow(1f - u, 2.4f);
                data[i] = (brown * 0.65f + thump * 0.45f) * env;
            }

            _proceduralFootstepClip = AudioClip.Create("Synth_Footstep", samples, 1, sampleRate, false);
            _proceduralFootstepClip.SetData(data, 0);
        }

        void OnDestroy()
        {
            if (_proceduralFootstepClip != null)
                Destroy(_proceduralFootstepClip);
        }

        void InitMapBounds()
        {
            string scene = SceneManager.GetActiveScene().name;
            _hasMapBounds = true;
            switch (scene)
            {
                case "Beach":
                    _mapBounds = new MapBounds { MinX = -46.5f, MaxX = 46.5f, MinZ = -16.5f, MaxZ = 55.5f, MinY = -4f };
                    break;
                case "Jungle":
                    _mapBounds = new MapBounds { MinX = -1f, MaxX = 151f, MinZ = -1f, MaxZ = 151f, MinY = 0f };
                    break;
                case "ArmyCamp":
                    _mapBounds = new MapBounds { MinX = -32.5f, MaxX = 32.5f, MinZ = -32.5f, MaxZ = 53.5f, MinY = -3.5f };
                    break;
                case "TowerSite":
                    _mapBounds = new MapBounds { MinX = -17.5f, MaxX = 17.5f, MinZ = -51.5f, MaxZ = 22.5f, MinY = -7f };
                    break;
                default:
                    _hasMapBounds = false;
                    _mapBounds = new MapBounds { MinY = -12f };
                    break;
            }
        }

        void CheckOutOfBoundsDeath()
        {
            if (_stats == null || _stats.IsDead) return;

            Vector3 p = transform.position;
            bool outOfBounds = p.y < _mapBounds.MinY ||
                (_hasMapBounds && (p.x < _mapBounds.MinX || p.x > _mapBounds.MaxX || p.z < _mapBounds.MinZ || p.z > _mapBounds.MaxZ));

            if (outOfBounds)
                _stats.Kill();
        }

        void SnapSpawnToGround()
        {
            if (SceneManager.GetActiveScene().name == "ArmyCamp" && QuestState.TowerActivated)
            {
                var gate = FindAnyObjectByType<Gamora.World.TowerEntranceGate>();
                if (gate != null)
                {
                    _cc.enabled = false;
                    transform.position = gate.transform.position - gate.transform.forward * 4f + Vector3.up * 0.5f;
                    transform.rotation = Quaternion.LookRotation(-gate.transform.forward, Vector3.up);
                    _cc.enabled = true;
                }
            }

            if (Physics.Raycast(transform.position + Vector3.up * 2.5f, Vector3.down, out var hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                _cc.enabled = false;
                transform.position = new Vector3(transform.position.x, hit.point.y + 0.08f, transform.position.z);
                _cc.enabled = true;
            }
        }

        void SetupWalkableBridgeAndBounds()
        {
            bool hasBridge = false;
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (t == null || !t.name.Contains("Bridge")) continue;
                var renderers = t.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;

                hasBridge = true;
                if (t.Find("WalkableBridgeDeck") != null) continue;

                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    b.Encapsulate(renderers[i].bounds);

                var deck = new GameObject("WalkableBridgeDeck");
                deck.transform.SetParent(t, true);
                deck.transform.position = new Vector3(b.center.x, b.min.y + 0.18f, b.center.z);
                deck.transform.rotation = Quaternion.identity;
                var box = deck.AddComponent<BoxCollider>();
                box.size = new Vector3(Mathf.Min(b.size.x, 2.2f), 0.25f, b.size.z);
            }

            if (hasBridge)
            {
                var boundOcean = GameObject.Find("Bound_Ocean");
                if (boundOcean != null)
                {
                    foreach (var col in boundOcean.GetComponentsInChildren<Collider>(true))
                        col.enabled = false;
                }
            }
        }
    }
}
