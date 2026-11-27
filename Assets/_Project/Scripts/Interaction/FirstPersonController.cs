using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Interaction
{
    /// <summary>
    /// First-person look + WASD movement. Uses Unity's legacy Input axes so it works in
    /// a fresh URP project; if the project is configured for the new Input System only,
    /// set Player Settings > Active Input Handling to "Both".
    ///
    /// Look is disabled while a full-screen UI is open (FrontDeskUI calls SetLookEnabled).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField, Min(0f)] private float _walkSpeed = 3.5f;
        [SerializeField, Min(0f)] private float _sprintSpeed = 5.5f;
        [SerializeField, Min(0f)] private float _jumpHeight = 1.1f;
        [SerializeField] private float _gravity = -18f;

        [Header("Look")]
        [SerializeField] private Transform _cameraPivot;
        [SerializeField, Min(0.01f)] private float _mouseSensitivity = 2f;
        [SerializeField, Range(1f, 89f)] private float _maxPitch = 85f;

        [Header("Cursor")]
        [SerializeField] private bool _lockCursorOnStart = true;

        private CharacterController _controller;
        private float _pitch;
        private float _verticalVelocity;
        private bool _lookEnabled = true;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            if (_cameraPivot == null && Camera.main != null)
            {
                _cameraPivot = Camera.main.transform;
            }
        }

        private void Start()
        {
            if (_lockCursorOnStart)
            {
                LockCursor(true);
            }
        }

        private void Update()
        {
            if (_lookEnabled)
            {
                HandleLook();
            }

            HandleMovement();
        }

        /// <summary>Latches look input. When false, the cursor is released for UI use.</summary>
        public void SetLookEnabled(bool enabled)
        {
            _lookEnabled = enabled;
            LockCursor(enabled);
        }

        public void Teleport(Vector3 position)
        {
            if (_controller == null)
            {
                _controller = GetComponent<CharacterController>();
            }

            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;
        }

        private void HandleLook()
        {
            float mouseX = Input.GetAxisRaw("Mouse X") * _mouseSensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * _mouseSensitivity;

            transform.Rotate(Vector3.up, mouseX, Space.Self);

            _pitch = Mathf.Clamp(_pitch - mouseY, -_maxPitch, _maxPitch);
            if (_cameraPivot != null)
            {
                _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleMovement()
        {
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");

            Vector3 direction = transform.right * horizontal + transform.forward * vertical;
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }

            float speed = Input.GetKey(KeyCode.LeftShift) ? _sprintSpeed : _walkSpeed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_controller.isGrounded && Input.GetButtonDown("Jump"))
            {
                _verticalVelocity = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
            }

            _verticalVelocity += _gravity * Time.deltaTime;

            Vector3 velocity = direction * speed;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
