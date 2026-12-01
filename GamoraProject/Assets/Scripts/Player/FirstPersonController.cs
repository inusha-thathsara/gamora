using UnityEngine;
using UnityEngine.InputSystem;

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

        CharacterController _cc;
        PlayerStats _stats;
        float _verticalVelocity;
        float _pitch;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _stats = GetComponent<PlayerStats>();
            if (cameraPivot == null && Camera.main != null)
                cameraPivot = Camera.main.transform;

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

            bool wantsSprint = kb.leftShiftKey.isPressed && input.sqrMagnitude > 0.01f;
            bool isSprinting = wantsSprint && (_stats == null || (_stats.CanSprint && _stats.TryDrainStamina(sprintStaminaCostPerSec * Time.deltaTime)));

            float speed = isSprinting ? sprintSpeed : walkSpeed;

            if (_cc.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;

            if (_cc.isGrounded && kb.spaceKey.wasPressedThisFrame)
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = input * speed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);
        }
    }
}
