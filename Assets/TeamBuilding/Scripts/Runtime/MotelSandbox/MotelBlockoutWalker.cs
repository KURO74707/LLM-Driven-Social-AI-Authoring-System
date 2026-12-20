using UnityEngine;
using UnityEngine.InputSystem;

namespace MotelSandbox
{
    /// <summary>
    /// Minimal walker for the motel blockout: a grey capsule moved with WASD under a high three-quarter
    /// follow camera (the angle of Emily's art reference). Q/E turn the camera in 45 degree steps,
    /// the mouse wheel zooms, Left Ctrl crouches (to test hiding behind cars), Left Shift walks faster.
    /// Blockout only: no NPCs, talk or LLM.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MotelBlockoutWalker : MonoBehaviour
    {
        public Camera view;
        public float walkSpeed = 3.5f;
        public float sprintMultiplier = 2f;
        public float pitch = 52f;
        public float yaw = 0f;
        public float distance = 15f;
        public float minDistance = 7f;
        public float maxDistance = 26f;
        public float standHeight = 1.8f;
        public float crouchHeight = 1.0f;

        private CharacterController motor;
        private Transform body;
        private float targetYaw, fall;

        private void Awake()
        {
            motor = GetComponent<CharacterController>();
            body = transform.Find("Body");
            targetYaw = yaw;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.qKey.wasPressedThisFrame) targetYaw -= 45f;
            if (kb.eKey.wasPressedThisFrame) targetYaw += 45f;
            yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-12f * Time.deltaTime));
            var scroll = Mouse.current?.scroll.ReadValue().y ?? 0f;
            if (Mathf.Abs(scroll) > .01f) distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 1.5f, minDistance, maxDistance);

            var input = new Vector2(
                (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            input = Vector2.ClampMagnitude(input, 1f);
            var flat = Quaternion.Euler(0, yaw, 0);
            var move = flat * new Vector3(input.x, 0, input.y);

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
            var rot = Quaternion.Euler(pitch, yaw, 0);
            var focus = transform.position + Vector3.up * 1f;
            view.transform.SetPositionAndRotation(focus - rot * Vector3.forward * distance, rot);
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(12, 10, 520, 22), "WASD move   Shift faster   Ctrl crouch   Q/E turn camera   Wheel zoom");
        }
    }
}
