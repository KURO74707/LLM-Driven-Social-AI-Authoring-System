using UnityEngine;
using UnityEngine.InputSystem;

namespace MotelSandbox
{
    /// <summary>
    /// Third-person player for the motel sandbox: a grey capsule with a close over-the-shoulder camera
    /// (Resident Evil 4 style). The mouse turns the player and tilts the camera; WASD moves relative to where
    /// you look. Every camera number is an Inspector field and updates live. Left Ctrl crouches, Left Shift
    /// jogs, E interacts (hold E at the crate to push). Input pauses while the chat box or phone is open.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MotelPlayer : MonoBehaviour
    {
        [Header("Camera (over the shoulder)")]
        public Camera view;
        [Tooltip("Only the floating area names follow the camera. Room numbers stay on the doors.")]
        public Transform areaLabels;
        [Tooltip("Camera position relative to the player, in the player's facing space: x = right of the shoulder, y = up, z = back (negative).")]
        public Vector3 shoulderOffset = new(.65f, 1.65f, -2.4f);
        [Tooltip("Point the camera looks at, relative to the player (x right, y up, z forward).")]
        public Vector3 lookAtOffset = new(.45f, 1.45f, 2f);
        [Range(20f, 90f)] public float fieldOfView = 55f;
        [Tooltip("Mouse sensitivity, degrees per mouse count.")]
        [Min(.01f)] public float mouseSensitivity = .12f;
        public bool invertY;
        [Tooltip("How far you can look up and down, in degrees.")]
        public float minPitch = -35f, maxPitch = 50f;
        [Tooltip("How quickly the camera follows. 0 = locked to the player.")]
        [Min(0f)] public float followSmoothing = .04f;
        [Tooltip("Keep the camera out of walls.")]
        public bool avoidWalls = true;
        public LayerMask wallMask = ~0;

        [Header("Movement")]
        [Min(0f)] public float walkSpeed = 3.2f;
        [Min(1f)] public float jogMultiplier = 1.8f;
        [Min(.5f)] public float standHeight = 1.8f;
        [Min(.5f)] public float crouchHeight = 1.0f;

        [Header("Interaction")]
        [Min(.5f)] public float interactRange = 2.2f;

        /// <summary>Set by the chat box and phone; movement and look stop while true.</summary>
        public bool InputLocked { get; set; }
        public bool Crouching { get; private set; }
        public bool HoldingInteract { get; private set; }
        public float Pitch => pitch;
        /// <summary>While set, the camera eases to this pose (peeking through room 4's door gap).</summary>
        public Transform PeekPose { get; set; }

        private CharacterController motor;
        private Transform body;
        private Renderer bodyRenderer;
        private float pitch, fall;
        private Vector3 camPos;
        private Vector3 knock;
        private float peekBlend;

        private void Awake()
        {
            motor = GetComponent<CharacterController>();
            body = transform.Find("Body");
            if (body) bodyRenderer = body.GetComponent<Renderer>();
            if (view) camPos = DesiredCameraPosition();
        }

        private void OnEnable() => SetCursor(true);
        private void OnDisable()
        {
            if (bodyRenderer) bodyRenderer.forceRenderingOff = false;
            SetCursor(false);
        }

        public static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>Shoved by an NPC.</summary>
        public void Knock(Vector3 push) => knock += push;

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool free = !InputLocked && kb != null;

            if (free && Cursor.lockState == CursorLockMode.Locked && mouse != null)
            {
                var d = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(0, d.x, 0);
                pitch = Mathf.Clamp(pitch + (invertY ? d.y : -d.y), minPitch, maxPitch);
            }
            if (!InputLocked && mouse != null && mouse.leftButton.wasPressedThisFrame) SetCursor(true);

            Vector2 input = Vector2.zero;
            if (free)
                input = Vector2.ClampMagnitude(new Vector2(
                    (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                    (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)), 1f);
            Crouching = free && kb.leftCtrlKey.isPressed;
            HoldingInteract = free && kb.eKey.isPressed;

            float speed = walkSpeed * (free && kb.leftShiftKey.isPressed && !Crouching ? jogMultiplier : 1f) * (Crouching ? .5f : 1f);
            var move = transform.rotation * new Vector3(input.x, 0, input.y) * speed;
            fall = motor.isGrounded ? -1f : fall - 9.81f * Time.deltaTime;
            motor.Move((move + Vector3.up * fall + knock * 6f) * Time.deltaTime);
            knock = Vector3.MoveTowards(knock, Vector3.zero, 6f * Time.deltaTime * Mathf.Max(1f, knock.magnitude));

            float h = Crouching ? crouchHeight : standHeight;
            motor.height = h;
            motor.center = Vector3.up * h / 2f;
            if (body)
            {
                body.localPosition = Vector3.up * h / 2f;
                body.localScale = new Vector3(.7f, h / 2f, .7f);
            }
        }

        private void LateUpdate()
        {
            if (!view) return;
            var target = DesiredCameraPosition();
            camPos = followSmoothing <= 0f ? target : Vector3.Lerp(camPos, target, 1f - Mathf.Exp(-Time.deltaTime / followSmoothing));
            // A wall can push the camera right into the capsule at the front desk.
            if (bodyRenderer) bodyRenderer.forceRenderingOff = (camPos - Pivot).sqrMagnitude < 1.5f * 1.5f;
            var look = LookPoint();
            var rot = Quaternion.LookRotation(look - camPos);
            peekBlend = Mathf.MoveTowards(peekBlend, PeekPose ? 1f : 0f, Time.deltaTime / .45f);
            if (peekBlend > 0f && PeekPose)
            {
                float k = Mathf.SmoothStep(0f, 1f, peekBlend);
                view.transform.SetPositionAndRotation(Vector3.Lerp(camPos, PeekPose.position, k), Quaternion.Slerp(rot, PeekPose.rotation, k));
                view.fieldOfView = Mathf.Lerp(fieldOfView, 50f, k);
                if (bodyRenderer) bodyRenderer.forceRenderingOff = true;
            }
            else
            {
                view.transform.SetPositionAndRotation(camPos, rot);
                view.fieldOfView = fieldOfView;
            }
            if (Application.isPlaying && areaLabels)
                for (int i = 0; i < areaLabels.childCount; i++)
                    areaLabels.GetChild(i).rotation = view.transform.rotation;
        }

        private Quaternion Aim => transform.rotation * Quaternion.Euler(pitch, 0, 0);
        private Vector3 Pivot => transform.position + Vector3.up * (Crouching ? crouchHeight * .85f : shoulderOffset.y);
        private Vector3 LookPoint() => Pivot + transform.right * lookAtOffset.x + Vector3.up * (lookAtOffset.y - shoulderOffset.y) + Aim * Vector3.forward * lookAtOffset.z;

        private Vector3 DesiredCameraPosition()
        {
            var pivot = Pivot;
            var offset = transform.right * shoulderOffset.x + Aim * new Vector3(0, 0, shoulderOffset.z);
            var want = pivot + offset;
            if (avoidWalls && Physics.SphereCast(pivot, .2f, offset.normalized, out var hit, offset.magnitude, wallMask, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(transform))
                want = pivot + offset.normalized * Mathf.Max(.3f, hit.distance - .05f);
            return want;
        }

        private void OnValidate()
        {
            maxPitch = Mathf.Max(maxPitch, minPitch);
            if (!Application.isPlaying && view)
            {
                camPos = DesiredCameraPosition();
                LateUpdate();
            }
        }
    }
}
