using UnityEngine;
using UnityEngine.InputSystem;

namespace MotelSandbox
{
    /// <summary>
    /// Minimal walker for the motel blockout: a grey capsule moved with WASD under a fixed high three-quarter
    /// follow camera (the angle of Emily's art reference). All camera numbers are tuned in the Inspector,
    /// and changes show live in Play Mode. Left Ctrl crouches (to test hiding behind cars), Left Shift walks faster.
    /// Blockout only: no NPCs, talk or LLM.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MotelBlockoutWalker : MonoBehaviour
    {
        [Header("Camera")]
        public Camera view;
        [Tooltip("Degrees the camera looks down. 90 = straight down.")]
        [Range(10f, 90f)] public float pitch = 52f;
        [Tooltip("Compass direction the camera faces. 0 = looking north, away from the road.")]
        [Range(-180f, 180f)] public float yaw = 0f;
        [Tooltip("Distance from the focus point to the camera, in metres.")]
        [Min(1f)] public float distance = 15f;
        [Tooltip("Height above the player's feet that the camera looks at.")]
        public float focusHeight = 1f;
        [Tooltip("Extra offset of the focus point, in camera-facing space (x = right, z = forward).")]
        public Vector3 focusOffset = Vector3.zero;
        [Range(10f, 90f)] public float fieldOfView = 40f;
        [Tooltip("How quickly the camera catches up with the player. 0 = locked to the player.")]
        [Min(0f)] public float followSmoothing = 0f;
        [Tooltip("Let the mouse wheel change the distance during play.")]
        public bool wheelZoom = true;
        [Min(1f)] public float minDistance = 7f;
        [Min(1f)] public float maxDistance = 26f;
        [Min(.1f)] public float wheelStep = 1.5f;

        [Header("Movement")]
        [Min(0f)] public float walkSpeed = 3.5f;
        [Min(1f)] public float sprintMultiplier = 2f;
        [Min(.5f)] public float standHeight = 1.8f;
        [Min(.5f)] public float crouchHeight = 1.0f;

        private CharacterController motor;
        private Transform body;
        private Vector3 focus;
        private float fall;

        private void Awake()
        {
            motor = GetComponent<CharacterController>();
            body = transform.Find("Body");
            focus = FocusTarget();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            var scroll = Mouse.current?.scroll.ReadValue().y ?? 0f;
            if (wheelZoom && Mathf.Abs(scroll) > .01f)
                distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * wheelStep, minDistance, maxDistance);

            var input = new Vector2(
                (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            input = Vector2.ClampMagnitude(input, 1f);
            var move = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y);

            bool crouch = kb.leftCtrlKey.isPressed;
            float speed = walkSpeed * (kb.leftShiftKey.isPressed && !crouch ? sprintMultiplier : 1f) * (crouch ? .5f : 1f);
            fall = motor.isGrounded ? -1f : fall - 9.81f * Time.deltaTime;
            motor.Move((move * speed + Vector3.up * fall) * Time.deltaTime);
            if (move.sqrMagnitude > .01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), 1f - Mathf.Exp(-14f * Time.deltaTime));

            float h = crouch ? crouchHeight : standHeight;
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
            var target = FocusTarget();
            focus = followSmoothing <= 0f ? target : Vector3.Lerp(focus, target, 1f - Mathf.Exp(-Time.deltaTime / followSmoothing));
            var rot = Quaternion.Euler(pitch, yaw, 0);
            view.transform.SetPositionAndRotation(focus - rot * Vector3.forward * distance, rot);
            view.fieldOfView = fieldOfView;
        }

        private Vector3 FocusTarget()
            => transform.position + Vector3.up * focusHeight + Quaternion.Euler(0, yaw, 0) * focusOffset;

        private void OnValidate()
        {
            maxDistance = Mathf.Max(maxDistance, minDistance);
            if (Application.isPlaying) return;
            // Preview the framing in the Scene/Game view while editing.
            if (view) { focus = FocusTarget(); LateUpdate(); }
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(12, 10, 520, 22), "WASD move   Shift faster   Ctrl crouch" + (wheelZoom ? "   Wheel zoom" : ""));
        }
    }
}
