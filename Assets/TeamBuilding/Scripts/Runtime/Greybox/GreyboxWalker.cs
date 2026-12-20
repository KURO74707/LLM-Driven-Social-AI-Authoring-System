using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Stand-alone over-the-shoulder walker for the island grey box. Same speed and camera numbers as
/// <see cref="PlayerController"/> (from <see cref="IslandTuning"/>), with no GameSession, app or NPCs,
/// so walk times and sightlines feel the same as in the real game.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class GreyboxWalker : MonoBehaviour
{
    public InputActionAsset controls;
    public Camera view;
    public IslandTuning rules = new IslandTuning();
    [Tooltip("Hold Left Shift to move this many times faster. Stopwatch times are only fair at walking speed.")]
    public float sprintMultiplier = 2.5f;

    private CharacterController motor;
    private InputActionMap map;
    private float velocity, pitch;
    private int occluders;

    public bool Sprinting => Keyboard.current?.leftShiftKey.isPressed == true;

    private void Awake()
    {
        motor = GetComponent<CharacterController>();
        occluders = LayerMask.GetMask("Occluder");
        pitch = Mathf.Clamp(rules.InitialPitch, IslandTuning.MinPitch, IslandTuning.MaxPitch);
    }

    private void OnEnable()
    {
        map = controls.FindActionMap("Island", true);
        map.Enable();
        Lock(true);
    }

    private void OnDisable()
    {
        map?.Disable();
        Lock(false);
    }

    private static void Lock(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Lock(false);
        if (Mouse.current?.leftButton.wasPressedThisFrame == true) Lock(true);

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            var look = map["Look"].ReadValue<Vector2>() * rules.LookSensitivity;
            transform.Rotate(0, look.x, 0);
            pitch = Mathf.Clamp(pitch - look.y, IslandTuning.MinPitch, IslandTuning.MaxPitch);
        }

        var move = map["Move"].ReadValue<Vector2>();
        float speed = rules.WalkSpeed * (Sprinting ? sprintMultiplier : 1);
        velocity = motor.isGrounded ? -1 : velocity - rules.Gravity * Time.deltaTime;
        motor.Move((transform.TransformDirection(move.x, 0, move.y) * speed + Vector3.up * velocity) * Time.deltaTime);
        PlaceCamera();
    }

    // Same rig as PlayerController.PlaceCamera.
    private void PlaceCamera()
    {
        if (!view) return;
        view.fieldOfView = Mathf.Clamp(rules.CameraFov, IslandTuning.MinFov, IslandTuning.MaxFov);
        var pivot = transform.position + Vector3.up * rules.CameraHeight;
        var rotation = transform.rotation * Quaternion.Euler(pitch, 0, 0);
        float shoulder = Mouse.current?.rightButton.isPressed == true ? -rules.ShoulderOffset : rules.ShoulderOffset;
        var offset = rotation * new Vector3(shoulder, 0, -rules.CameraDistance);
        offset = Vector3.ClampMagnitude(offset, IslandTuning.MaxCameraDistance);
        if (Physics.SphereCast(pivot, rules.CameraRadius, offset.normalized, out var hit,
                offset.magnitude, occluders, QueryTriggerInteraction.Ignore))
            offset = offset.normalized * hit.distance;
        view.transform.SetPositionAndRotation(pivot + offset, rotation);
    }
}
