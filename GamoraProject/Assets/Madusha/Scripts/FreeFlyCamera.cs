using UnityEngine;
using UnityEngine.InputSystem;

namespace Gamora.Tools
{
    public class FreeFlyCamera : MonoBehaviour
    {
        [SerializeField] private float _moveSpeed = 6f;
        [SerializeField] private float _fastMultiplier = 3f;
        [SerializeField] private float _slowMultiplier = 0.3f;
        [SerializeField] private float _lookSensitivity = 0.12f;
        [SerializeField] private float _smoothing = 8f;
        [SerializeField] private float _keyTurnSpeed = 70f;

        private float _yaw;
        private float _pitch;
        private Vector3 _velocity;

        private void Start()
        {
            var angles = transform.eulerAngles;
            _yaw = angles.y;
            _pitch = angles.x > 180f ? angles.x - 360f : angles.x;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null)
            {
                return;
            }

            if (mouse.rightButton.isPressed)
            {
                var lookDelta = mouse.delta.ReadValue();
                _yaw += lookDelta.x * _lookSensitivity;
                _pitch -= lookDelta.y * _lookSensitivity;
            }

            var turnStep = _keyTurnSpeed * Time.deltaTime;
            if (keyboard.leftArrowKey.isPressed) _yaw -= turnStep;
            if (keyboard.rightArrowKey.isPressed) _yaw += turnStep;
            if (keyboard.upArrowKey.isPressed) _pitch -= turnStep;
            if (keyboard.downArrowKey.isPressed) _pitch += turnStep;

            _pitch = Mathf.Clamp(_pitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            var input = Vector3.zero;
            if (keyboard.wKey.isPressed) input += Vector3.forward;
            if (keyboard.sKey.isPressed) input += Vector3.back;
            if (keyboard.dKey.isPressed) input += Vector3.right;
            if (keyboard.aKey.isPressed) input += Vector3.left;
            if (keyboard.eKey.isPressed) input += Vector3.up;
            if (keyboard.qKey.isPressed) input += Vector3.down;

            var speed = _moveSpeed;
            if (keyboard.leftShiftKey.isPressed) speed *= _fastMultiplier;
            if (keyboard.leftCtrlKey.isPressed) speed *= _slowMultiplier;

            var targetVelocity = transform.TransformDirection(input.normalized) * speed;
            _velocity = Vector3.Lerp(_velocity, targetVelocity, 1f - Mathf.Exp(-_smoothing * Time.deltaTime));
            transform.position += _velocity * Time.deltaTime;
        }
    }
}
