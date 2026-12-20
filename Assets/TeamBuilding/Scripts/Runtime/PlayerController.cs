using System.Linq;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;

// Update the view before NPCs evaluate supervision on the same frame.
[DefaultExecutionOrder(-100)]
public sealed class PlayerController : MonoBehaviour
{
    public GameSession game;
    public CharacterController motor;
    public InputActionAsset controls;
    public ForageSpotMarker[] spots = System.Array.Empty<ForageSpotMarker>();
    private PrototypeRun run;
    private ForageSpotMarker gathering;
    private float held;
    public bool Pushing { get; private set; }
    private InputActionMap map;
    private Vector3 stumble;
    private float remaining, velocity, pitch;
    private int occluders;
    private IslandTuning Rules => game.Rules;

    private void Start()
    {
        run = game.GetComponent<PrototypeRun>();
        pitch = Mathf.Clamp(Rules.InitialPitch, IslandTuning.MinPitch, IslandTuning.MaxPitch);
        occluders = LayerMask.GetMask("Occluder");
        PlaceCamera();
    }

    private void OnEnable()
    {
        map = controls.FindActionMap("Island", true);
        map.Enable();
    }

    private void OnDisable()
    {
        map.Disable();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ApplyShove(Vector3 impulse)
    {
        remaining = Rules.StumbleSeconds;
        stumble = impulse.normalized * (Rules.ShoveDistance / remaining);
        Pushing = false;
    }

    public void Carry(Vector3 grip)
    {
        // Stay aligned on the incline even when each frame's progress is below
        // the CharacterController's minimum movement distance.
        var offset = Vector3.ProjectOnPlane(grip - transform.position, Vector3.up);
        motor.Move(offset);
        PlaceCamera();
    }

    private void Update()
    {
        Pushing = false;
        if (map["Debug"].WasPressedThisFrame()) game.debugPanel.Toggle();
        if (!game.Running) return;
        if (!game.Chat.IsOpen && map["App"].WasPressedThisFrame()) game.app.Toggle();
        game.app.Prompt("");
        if (remaining > 0 || game.app.IsOpen || game.Chat.IsOpen || map["Talk"].WasPressedThisFrame())
            gathering = null;
        if (remaining > 0)
        {
            motor.Move(stumble * Mathf.Min(Time.deltaTime, remaining));
            remaining -= Time.deltaTime;
            PlaceCamera();
            return;
        }
        if (game.app.IsOpen || game.Intro && game.Intro.Choosing) return;

        var look = map["Look"].ReadValue<Vector2>() * Rules.LookSensitivity;
        transform.Rotate(0, look.x, 0);
        pitch = Mathf.Clamp(pitch - look.y, IslandTuning.MinPitch, IslandTuning.MaxPitch);
        if (game.Chat.IsOpen || map["Talk"].WasPressedThisFrame())
        {
            PlaceCamera();
            game.Chat.HandleInput(map);
            return;
        }
        var move = map["Move"].ReadValue<Vector2>();
        velocity = motor.isGrounded ? -1 : velocity - Rules.Gravity * Time.deltaTime;
        motor.Move((transform.TransformDirection(move.x, 0, move.y) * Rules.WalkSpeed + Vector3.up * velocity) * Time.deltaTime);

        PlaceCamera();
        var npc = game.senses.InteractionTarget();
        if (npc && (!game.Intro || !game.Intro.Seated) && map["Shove"].WasPressedThisFrame())
        {
            game.events.Post(SocialEventKind.Shove, GameSession.Player, npc.Id);
            npc.Knock(transform);
        }
        bool use = map["Interact"].WasPressedThisFrame();
        if (game.Intro && game.Intro.AtTent(use)) return;
        var clue = game.pickups.FirstOrDefault(p => p.gameObject.activeSelf &&
            Vector3.Distance(p.transform.position, transform.position) <= Rules.PickupRange);
        bool canPush = (!game.Intro || game.Intro.CanPush) && game.job.PlayerPoint();
        var spot = !clue && run && !canPush ? NearbySpot() : null;
        if (spot != gathering) held = 0;
        gathering = spot;
        if (clue)
        {
            game.app.Prompt("E: pick up  /  " + clue.clue.displayName);
            if (use) clue.Collect(game.inventory);
        }
        else if (canPush)
        {
            Pushing = map["Push"].IsPressed();
            game.app.Prompt(Pushing ? "Pushing  /  Release E to stop" : "Hold E to push");
            if (Pushing) game.job.Begin();
        }
        else if (spot)
        {
            held = map["Interact"].IsPressed() ? held + Time.deltaTime : 0;
            if (held > 0 && held >= Rules.ForageSeconds)
            {
                spot.Gather(game, run);
                held = 0;
            }
            else
            {
                string progress = held > 0 ? $"   {held / Rules.ForageSeconds:P0}" : "";
                game.app.Prompt($"Hold E to gather {spot.supply}   /   {run.Stash.Remaining(spot.Spot)} left{progress}");
            }
        }
        else if (npc && (!game.Intro || !game.Intro.Seated))
        {
            bool following = npc.Behavior == NpcBehavior.Follow;
            bool invite = !npc.OnTrip && !game.job.Active && (npc.Behavior == NpcBehavior.Idle || following);
            game.app.Prompt(npc.definition.displayName + "   F  Shove" + (invite ? following ? "   E  Wait here" : "   E  Walk with me" : ""));
            if (invite && use)
            {
                foreach (var other in game.bodies)
                    if (other != npc && other.Behavior == NpcBehavior.Follow) other.Follow();
                npc.Follow();
            }
        }
    }

    private ForageSpotMarker NearbySpot()
    {
        foreach (var spot in spots)
            if (Vector3.Distance(spot.transform.position, transform.position) <= Rules.PickupRange &&
                run.Stash.Remaining(spot.Spot) > 0) return spot;
        return null;
    }

    private void PlaceCamera()
    {
        game.view.fieldOfView = Mathf.Clamp(Rules.CameraFov, IslandTuning.MinFov, IslandTuning.MaxFov);
        var pivot = transform.position + Vector3.up * Rules.CameraHeight;
        var rotation = transform.rotation * Quaternion.Euler(pitch, 0, 0);
        float shoulder = Mouse.current?.rightButton.isPressed == true ? -Rules.ShoulderOffset : Rules.ShoulderOffset;
        // Sweep the whole diagonal so the shoulder can't poke through a corner.
        var offset = rotation * new Vector3(shoulder, 0, -Rules.CameraDistance);
        offset = Vector3.ClampMagnitude(offset, IslandTuning.MaxCameraDistance);
        if (Physics.SphereCast(pivot, Rules.CameraRadius, offset.normalized, out var hit,
                offset.magnitude, occluders, QueryTriggerInteraction.Ignore))
            offset = offset.normalized * hit.distance;
        game.view.transform.SetPositionAndRotation(pivot + offset, rotation);
    }
}
