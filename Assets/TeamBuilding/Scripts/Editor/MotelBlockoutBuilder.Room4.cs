using UnityEditor;
using UnityEngine;

/// <summary>
/// Room 4 (Dec 24, Emily): the door isn't smashed any more, it's left ajar. Through the gap the player can glimpse a
/// room after a fight (pillows on the floor, drawers out, something broken by the dresser), lit only by the bedside
/// lamp, so it's readable but not every detail is. The room can't be entered.
/// Room 4 spans x 4..8, z 8..12 (door wall at z 8, door x 6.1..7.1, hinge on the west side), floor at y .12.
/// </summary>
public static partial class MotelBlockoutBuilder
{
    private const float Room4X0 = 4f, Room4X1 = 8f, Room4Wall = .2f, Room4Floor = .12f;
    private const float Room4DoorHalf = .5f, Room4AjarYaw = -26f; // about 10 cm clear view past the 25 cm wall (modelling thread renders, Dec 24)
    public const string Room4InteriorFbx = "Assets/TeamBuilding/Art/Room4Interior/Room4Interior.fbx";

    /// <summary>Hollow shell for room 4 (grey walls with colliders) and a closed-off doorway.</summary>
    private static void Room4Walls(Transform r, float z0, float z1, float h)
    {
        float doorX = DoorX(4), dl = doorX - Room4DoorHalf, dr = doorX + Room4DoorHalf, t = Room4Wall;
        Wall("Room 4 front (west of door)", r, new Vector3((Room4X0 + dl) / 2, h / 2, z0 + t / 2), new Vector3(dl - Room4X0, h, t));
        Wall("Room 4 front (east of door)", r, new Vector3((dr + Room4X1) / 2, h / 2, z0 + t / 2), new Vector3(Room4X1 - dr, h, t));
        Wall("Room 4 lintel", r, new Vector3(doorX, (2.1f + Room4Floor + h) / 2, z0 + t / 2), new Vector3(dr - dl, h - 2.1f - Room4Floor, t));
        Wall("Room 4 back", r, new Vector3((Room4X0 + Room4X1) / 2, h / 2, z1 - t / 2), new Vector3(Room4X1 - Room4X0, h, t));
        Wall("Room 4 east", r, new Vector3(Room4X1 - t / 2, h / 2, (z0 + z1) / 2), new Vector3(t, h, z1 - z0));
        Wall("Room 4 west", r, new Vector3(Room4X0 + t / 2, h / 2, (z0 + z1) / 2), new Vector3(t, h, z1 - z0));
        Box("Room 4 ceiling", r, new Vector3((Room4X0 + Room4X1) / 2, h - .05f, (z0 + z1) / 2), new Vector3(Room4X1 - Room4X0, .1f, z1 - z0), "Room4");
        // Nobody walks in: an invisible stop across the doorway (kept in the NavMesh bake).
        var stop = new GameObject("Room 4 doorway stop").AddComponent<BoxCollider>();
        stop.transform.SetParent(r, false);
        stop.transform.position = new Vector3(doorX, 1.1f, z0 + t / 2);
        stop.size = new Vector3(dr - dl, 2.2f, t);
    }

    private static float DoorX(int n) => -8 + (n - 1) * 4 + 2.6f;

    /// <summary>Grey door leaf swung about 26 degrees inward on its west hinge.</summary>
    private static void Room4Door(Transform r, float x, float z0)
    {
        var hinge = new Vector3(x - Room4DoorHalf, 1.05f, z0 - .04f);
        var turn = Quaternion.Euler(0, Room4AjarYaw, 0);
        Box("Door 4 (ajar)", r, hinge + turn * new Vector3(Room4DoorHalf, 0, 0), new Vector3(1f, 2.1f, .08f), "Door", turn, false, false);
    }

    /// <summary>
    /// The inside of room 4: dark lining (always visible, even when the kit hides the grey walls), the mess (grey
    /// placeholders, or Art/Room4Interior/Room4Interior.fbx when it's imported, pivot at the room's floor centre)
    /// and the bedside lamp, the only light, which casts shadows so it doesn't leak through the walls.
    /// </summary>
    private static void Room4Interior()
    {
        var g = Group("Room 4 interior");
        const float z0 = 8f, z1 = 12f, h = 3f, inset = .22f, thin = .02f;
        float x0 = Room4X0 + inset, x1 = Room4X1 - inset, zf = z0 + inset, zb = z1 - inset, top = h - .12f;
        float cx = (x0 + x1) / 2, cz = (zf + zb) / 2, cy = (Room4Floor + top) / 2, wy = top - Room4Floor;
        float doorX = DoorX(4);
        Box("Lining floor", g, new Vector3(cx, Room4Floor + thin / 2, cz), new Vector3(x1 - x0, thin, zb - zf), "Room4", collider: false);
        Box("Lining ceiling", g, new Vector3(cx, top, cz), new Vector3(x1 - x0, thin, zb - zf), "Room4", collider: false);
        Box("Lining back", g, new Vector3(cx, cy, zb), new Vector3(x1 - x0, wy, thin), "Room4", collider: false);
        Box("Lining east", g, new Vector3(x1, cy, cz), new Vector3(thin, wy, zb - zf), "Room4", collider: false);
        Box("Lining west", g, new Vector3(x0, cy, cz), new Vector3(thin, wy, zb - zf), "Room4", collider: false);
        float dl = doorX - Room4DoorHalf, dr = doorX + Room4DoorHalf;
        Box("Lining front (west)", g, new Vector3((x0 + dl) / 2, cy, zf), new Vector3(dl - x0, wy, thin), "Room4", collider: false);
        Box("Lining front (east)", g, new Vector3((dr + x1) / 2, cy, zf), new Vector3(x1 - dr, wy, thin), "Room4", collider: false);
        Box("Lining front (lintel)", g, new Vector3(doorX, (2.2f + top) / 2, zf), new Vector3(dr - dl, top - 2.2f, thin), "Room4", collider: false);

        var mess = Group("Mess", g);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Room4InteriorFbx);
        if (model)
        {
            var m = (GameObject)PrefabUtility.InstantiatePrefab(model);
            m.name = "Room 4 interior (model)";
            m.transform.SetParent(mess, false);
            m.transform.position = new Vector3((Room4X0 + Room4X1) / 2, Room4Floor, (z0 + z1) / 2);
            foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }
        else
        {
            float f = Room4Floor;
            // Bed along the back wall, head to the east, rumpled and stripped; nightstand and lamp beside it.
            Box("Bed", mess, new Vector3(6f, f + .25f, 10.95f), new Vector3(1.5f, .5f, 1.4f), "Bedding", collider: false);
            Box("Nightstand", mess, new Vector3(6.72f, f + .3f, 11.4f), new Vector3(.45f, .6f, .45f), "Wood", collider: false);
            Box("Lamp, shade knocked crooked", mess, new Vector3(6.72f, f + .75f, 11.5f), new Vector3(.22f, .4f, .22f), "Window", Quaternion.Euler(0, 0, 14), false, false);
            Box("Pillow on the floor", mess, new Vector3(6.9f, f + .08f, 9.7f), new Vector3(.6f, .16f, .4f), "Bedding", Quaternion.Euler(0, 25, 8), false, false);
            Box("Pillow on the floor (2)", mess, new Vector3(5.9f, f + .08f, 9.25f), new Vector3(.6f, .16f, .4f), "Bedding", Quaternion.Euler(0, -40, 0), false, false);
            Box("Blanket half off", mess, new Vector3(5.55f, f + .2f, 10.3f), new Vector3(.4f, .4f, 1.3f), "Bedding", Quaternion.Euler(0, 0, 30), false, false);
            // Dresser on the west wall, drawers pulled out and one on the floor; its corner is where Otto fell.
            Box("Dresser", mess, new Vector3(4.5f, f + .45f, 10.2f), new Vector3(.5f, .9f, 1.3f), "Wood", collider: false);
            Box("Drawer out", mess, new Vector3(4.9f, f + .65f, 9.95f), new Vector3(.4f, .18f, .55f), "Wood", collider: false);
            Box("Drawer on the floor", mess, new Vector3(5.2f, f + .09f, 9.2f), new Vector3(.55f, .18f, .4f), "Wood", Quaternion.Euler(0, 35, 12), false, false);
            Box("Broken glass", mess, new Vector3(5.05f, f + .06f, 10.9f), new Vector3(.35f, .12f, .18f), "Trim", Quaternion.Euler(0, 60, 90), false, false);
            Box("Chair on its side", mess, new Vector3(5.6f, f + .22f, 8.85f), new Vector3(.45f, .45f, .5f), "Wood", Quaternion.Euler(0, 20, 90), false, false);
        }

        // The only light: the bedside lamp on the nightstand, its shade knocked crooked (bulb at (6.72, 1.045, 11.5),
        // per the Room4 kit; the lamp mesh casts no shadow so its shade doesn't block it). Always on (not a night light), warm and low, with soft shadows so it only escapes through the gap.
        var lamp = new GameObject("Room 4 bedside lamp").AddComponent<Light>();
        lamp.transform.SetParent(g, false);
        lamp.transform.position = new Vector3(6.72f, 1.045f, 11.5f);
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, .68f, .4f);
        lamp.range = 4f;
        lamp.intensity = .9f;
        lamp.shadows = LightShadows.Soft;

        // Where the camera goes when the player presses E on the door: eye height just outside the gap at the lock
        // side, looking in and to the left past the leaf. Tune in the scene; the game reads this transform.
        var peek = new GameObject("Room 4 peek").transform;
        peek.SetParent(g, false);
        peek.position = new Vector3(7.2f, 1.5f, 7.45f);
        peek.rotation = Quaternion.LookRotation(new Vector3(6.3f, .8f, 10.4f) - peek.position);

        // Interior reflections: without this the broken mirror and glossy bits reflect the bright outdoor sky.
        var probe = new GameObject("Room 4 reflections").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(g, false);
        probe.transform.position = new Vector3((Room4X0 + Room4X1) / 2, 1.4f, (z0 + z1) / 2);
        probe.size = new Vector3(Room4X1 - Room4X0, h, z1 - z0);
        probe.boxProjection = true;
        probe.importance = 10;
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
        probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = Color.black;
    }
}
