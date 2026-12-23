using System.Collections.Generic;
using System.IO;
using MotelSandbox;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the environment blockout for the motel sandbox (Dec 20): a small roadside motel courtyard at dusk (the sun sets over the evening; full night when the pour is done),
/// about 24 x 22 m. Environment only: no NPCs, no crate, no gameplay. A grey capsule walker is added so the
/// scale and the high three-quarter camera can be checked.
///
/// World axes: +X east, +Z north (away from the road), 1 unit = 1 m, ground top at y = 0.
///   Road + sidewalk ........ south edge (z -16 .. -10)
///   Office ................. south-west corner, door on its east side, window facing the courtyard
///   Ice / vending alcove ... west edge
///   Pipe pit ............... centre, 2 x 2 m, 1 m deep, cones, plank, mixer, bags
///   Rooms 1-4 .............. north row under a covered walkway (door 4 damaged)
///   Tool shed .............. north-east corner
///   Parking ................ east side, two cars (sedan near the pit, pickup near the rooms) = cover to overhear
/// </summary>
public static partial class MotelBlockoutBuilder
{
    private const string ScenePath = "Assets/TeamBuilding/Scenes/Motel_Blockout.unity";
    private const string MaterialFolder = "Assets/TeamBuilding/Art/MotelBlockout";

    // Pit: centre and half size (2 x 2 m), depth.
    private static readonly Vector2 PitCentre = new(0.5f, 0f);
    private const float PitHalf = 1f;
    private const float PitDepth = 1f;
    private const float SlabDepth = 1.2f;

    private static readonly (string role, Color color, bool unlit)[] Roles =
    {
        ("Road",      new Color(.12f, .12f, .13f), false),
        ("Asphalt",   new Color(.25f, .23f, .24f), false),
        ("Sidewalk",  new Color(.48f, .44f, .40f), false),
        ("Wall",      new Color(.74f, .63f, .50f), false),
        ("Trim",      new Color(.86f, .80f, .70f), false),
        ("Roof",      new Color(.34f, .25f, .21f), false),
        ("Door",      new Color(.46f, .17f, .15f), false),
        ("Broken",    new Color(.62f, .22f, .16f), false),
        ("Window",    new Color(1.0f, .78f, .45f), true),
        ("Desk",      new Color(.50f, .36f, .24f), false),
        ("Wood",      new Color(.56f, .42f, .27f), false),
        ("Dirt",      new Color(.38f, .29f, .21f), false),
        ("PitFloor",  new Color(.30f, .27f, .25f), false),
        ("Cone",      new Color(.92f, .45f, .14f), false),
        ("Metal",     new Color(.52f, .52f, .54f), false),
        ("Machine",   new Color(.70f, .72f, .74f), false),
        ("Vending",   new Color(.55f, .18f, .20f), false),
        ("Sedan",     new Color(.55f, .48f, .38f), false),
        ("Pickup",    new Color(.33f, .42f, .40f), false),
        ("Tyre",      new Color(.08f, .08f, .08f), false),
        ("Line",      new Color(.85f, .84f, .78f), false),
        ("Neon",      new Color(1.0f, .22f, .20f), true),
        ("Player",    new Color(.62f, .62f, .62f), false),
        ("Crate",     new Color(.60f, .47f, .30f), false),
        ("Concrete",  new Color(.62f, .61f, .58f), false),
        ("Otto",      new Color(.82f, .80f, .76f), false),
        ("Card",      new Color(.96f, .95f, .90f), true),
        ("Bram",      new Color(0x4F / 255f, 0x7C / 255f, 0xA8 / 255f), false),
        ("Juno",      new Color(0xB5 / 255f, 0x52 / 255f, 0x4A / 255f), false),
        ("Rook",      new Color(0x7A / 255f, 0x5A / 255f, 0x9E / 255f), false),
        ("Fly",       new Color(.05f, .05f, .05f), false),
        ("Label",     new Color(.78f, .74f, .64f), false),   // lit, so it takes the crate's light and shadow
        ("Stain",     new Color(.20f, .11f, .08f), false),
        ("Rust",      new Color(.48f, .27f, .15f), false),
        ("Mae",       new Color(0xC9 / 255f, 0xA2 / 255f, 0x3A / 255f), false),
    };

    private static readonly Dictionary<string, Material> Mats = new();
    private static Transform root;
    private static Light sun, moon;
    private static readonly List<Light> nightLights = new();
    private static int occluderLayer;

    [MenuItem("Team Building/Motel Sandbox/Build Motel Blockout")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Application.isBatchMode && File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Motel blockout",
                $"{ScenePath} already exists. Rebuild it from scratch?", "Rebuild", "Cancel")) return;

        var scene = BuildEnvironment();
        Walker();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log($"[MOTEL BLOCKOUT] Built {ScenePath}. Press Play: WASD move, Ctrl crouch, wheel zoom. Camera and evening settings are in the Inspector.");
    }

    /// <summary>Opens a new empty scene and builds the motel environment, lights and evening cycle into it (no player).</summary>
    private static UnityEngine.SceneManagement.Scene BuildEnvironment()
    {
        occluderLayer = LayerMask.NameToLayer("Occluder");
        BuildMaterials();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        root = new GameObject("Motel blockout").transform;

        nightLights.Clear();
        Lighting();
        Ground();
        Office();
        Alcove();
        Pit();
        Rooms();
        Shed();
        Parking();
        Lamps();
        Bounds();
        Labels();
        Evening();

        return scene;
    }

    // ---------------------------------------------------------------- layout

    private static void Lighting()
    {
        // Sun and moon are driven by MotelDuskCycle (added in Evening()), which also sets the sky and ambient light.
        sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;

        moon = new GameObject("Moon").AddComponent<Light>();
        moon.transform.SetParent(root, false);
        moon.type = LightType.Directional;
        moon.color = new Color(.60f, .68f, .95f);
        moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.Euler(55, 35, 0);

        RenderSettings.fog = false;
    }

    private static void Evening()
    {
        string skyPath = $"{MaterialFolder}/MB_DuskSky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        var skyShader = Shader.Find("Skybox/Procedural");
        if (!sky) { sky = new Material(skyShader); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.shader = skyShader;
        if (sky.HasProperty("_SunDisk")) sky.SetFloat("_SunDisk", 2f);   // high quality sun disk
        if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", .06f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;

        var cycle = new GameObject("Evening (dusk to night)").AddComponent<MotelDuskCycle>();
        cycle.transform.SetParent(root, false);
        cycle.ApplyDefaults();
        cycle.sun = sun;
        cycle.moon = moon;
        cycle.sky = sky;
        cycle.nightLights = new List<Light>(nightLights);
        cycle.CaptureNightLights();
        cycle.progress = 0f;
        cycle.Apply();
    }

    private static void Ground()
    {
        var g = Group("Ground");
        // Courtyard slab x -12..12, z -10..12, top y 0, with a 2 x 2 m hole for the pit.
        float minX = -12, maxX = 12, minZ = -10, maxZ = 12;
        float px0 = PitCentre.x - PitHalf, px1 = PitCentre.x + PitHalf;
        float pz0 = PitCentre.y - PitHalf, pz1 = PitCentre.y + PitHalf;
        Slab("Asphalt west", g, minX, px0, minZ, maxZ);
        Slab("Asphalt east", g, px1, maxX, minZ, maxZ);
        Slab("Asphalt south", g, px0, px1, minZ, pz0);
        Slab("Asphalt north", g, px0, px1, pz1, maxZ);

        Box("Sidewalk", g, new Vector3(0, -.05f, -11), new Vector3(28, .3f, 2), "Sidewalk");
        Box("Road", g, new Vector3(0, -.25f, -15), new Vector3(40, .3f, 6), "Road");
        Box("Road line", g, new Vector3(0, -.09f, -15), new Vector3(40, .02f, .15f), "Line", collider: false);
    }

    private static void Slab(string name, Transform parent, float x0, float x1, float z0, float z1)
        => Box(name, parent, new Vector3((x0 + x1) / 2, -SlabDepth / 2, (z0 + z1) / 2),
               new Vector3(x1 - x0, SlabDepth, z1 - z0), "Asphalt");

    private static void Office()
    {
        var o = Group("Office");
        // Footprint x -11.5..-5.5, z -9..-4, walls 3.2 m. Door on the east wall, window on the north wall.
        const float x0 = -11.5f, x1 = -5.5f, z0 = -9f, z1 = -4f, h = 3.2f, t = .25f;
        Box("Floor", o, new Vector3((x0 + x1) / 2, .02f, (z0 + z1) / 2), new Vector3(x1 - x0, .04f, z1 - z0), "Sidewalk", collider: false);
        Wall("South wall", o, new Vector3((x0 + x1) / 2, h / 2, z0 + t / 2), new Vector3(x1 - x0, h, t));
        Wall("West wall", o, new Vector3(x0 + t / 2, h / 2, (z0 + z1) / 2), new Vector3(t, h, z1 - z0));
        // East wall with a 1.5 m door gap at z -7.6..-6.1 (wide enough for NavMesh agents).
        Wall("East wall (south)", o, new Vector3(x1 - t / 2, h / 2, (z0 + -7.6f) / 2), new Vector3(t, h, -7.6f - z0));
        Wall("East wall (north)", o, new Vector3(x1 - t / 2, h / 2, (-6.1f + z1) / 2), new Vector3(t, h, z1 - -6.1f));
        // Leave clearance above the 2 m Humanoid bake height, including voxel rounding.
        Wall("Above door", o, new Vector3(x1 - t / 2, 2.75f, -6.85f), new Vector3(t, .9f, 1.5f));
        // North wall: sill + lit window + header.
        Wall("North wall sill", o, new Vector3((x0 + x1) / 2, .45f, z1 - t / 2), new Vector3(x1 - x0, .9f, t));
        Box("Office window (lit)", o, new Vector3((x0 + x1) / 2, 1.55f, z1 - t / 2), new Vector3(x1 - x0 - .6f, 1.3f, .08f), "Window");
        Wall("North wall header", o, new Vector3((x0 + x1) / 2, 2.7f, z1 - t / 2), new Vector3(x1 - x0, 1f, t));
        foreach (float x in new[] { x0 + .15f, x1 - .15f })
            Wall("Window post", o, new Vector3(x, 1.55f, z1 - t / 2), new Vector3(.3f, 1.3f, t));

        Box("Front desk", o, new Vector3(-8.6f, .55f, -6.2f), new Vector3(2.6f, 1.1f, .8f), "Desk");
        Box("Back counter", o, new Vector3(-11f, .5f, -7.2f), new Vector3(.6f, 1f, 2.6f), "Desk");
        var roof = Box("Roof (hidden so you can see inside)", o, new Vector3((x0 + x1) / 2, h + .15f, (z0 + z1) / 2),
            new Vector3(x1 - x0 + .6f, .3f, z1 - z0 + .6f), "Roof");
        roof.SetActive(false);

        Box("Security camera", o, new Vector3(x1 + .2f, 2.9f, -6.2f), new Vector3(.35f, .2f, .2f), "Metal", collider: false);
        Box("Payphone", o, new Vector3(x1 + .35f, .95f, -8.4f), new Vector3(.45f, 1.9f, .45f), "Metal", occluder: true);

        var v = Group("VACANCY sign", o);
        Cylinder("Post", v, new Vector3(-11.2f, 0, -10.3f), .12f, 4.2f, "Metal");
        Box("Sign (neon)", v, new Vector3(-11.2f, 4.4f, -10.3f), new Vector3(3f, .9f, .2f), "Neon", collider: false);
    }

    private static void Alcove()
    {
        var a = Group("Ice and vending alcove");
        // Three-sided nook on the west edge, x -12..-9.4, z 0..5, opening east.
        Wall("Back wall", a, new Vector3(-11.85f, 1.4f, 2.5f), new Vector3(.3f, 2.8f, 5f));
        Wall("North side", a, new Vector3(-10.7f, 1.4f, 4.85f), new Vector3(2.6f, 2.8f, .3f));
        Wall("South side", a, new Vector3(-10.7f, 1.4f, .15f), new Vector3(2.6f, 2.8f, .3f));
        Box("Alcove roof", a, new Vector3(-10.7f, 2.95f, 2.5f), new Vector3(2.9f, .2f, 5.2f), "Roof", collider: false);
        Box("Ice machine", a, new Vector3(-11.15f, .8f, 1.3f), new Vector3(1.1f, 1.6f, 1.2f), "Machine", occluder: true);
        var vending = Box("Vending machine", a, new Vector3(-11.2f, .95f, 3.7f), new Vector3(1f, 1.9f, 1.2f), "Vending", occluder: true);
        // Dec 23 (Emily approved the Blender vending machine): front faces +x, into the alcove opening.
        SwapInModel(vending, VendingFbx, VendingYaw);
    }

    private static void Pit()
    {
        var p = Group("Pipe pit");
        var c = new Vector3(PitCentre.x, 0, PitCentre.y);
        Box("Pit floor", p, c + Vector3.down * (PitDepth + .1f), new Vector3(PitHalf * 2, .2f, PitHalf * 2), "PitFloor");
        CylinderLying("Water pipe", p, c + new Vector3(0, -.8f, 0), .1f, PitHalf * 2, 90, "Metal");

        // Invisible guard so the walker can't drop into the pit (it couldn't climb out of a 1 m hole).
        var guard = new GameObject("Pit guard (invisible)") { layer = 2 }.AddComponent<BoxCollider>();
        guard.transform.SetParent(p, false);
        guard.transform.position = c + Vector3.up * .5f;
        guard.size = new Vector3(PitHalf * 2, 1f, PitHalf * 2);

        foreach (var (dx, dz) in new[] { (-1.4f, -1.4f), (1.4f, -1.4f), (-1.4f, 1.4f), (1.4f, 1.4f) })
            Cylinder("Cone", p, c + new Vector3(dx, 0, dz), .2f, .7f, "Cone");
        Box("Plank across the pit", p, c + new Vector3(0, .05f, .3f), new Vector3(2.8f, .08f, .35f), "Wood");
        Box("Dirt pile", p, c + new Vector3(-2.3f, .25f, .4f), new Vector3(1.4f, .5f, 1.8f), "Dirt", yaw: 15);

        var m = Group("Cement mixer", p);
        var mc = c + new Vector3(2.6f, 0, 1.1f);
        Box("Frame", m, mc + Vector3.up * .45f, new Vector3(.5f, .3f, 1.2f), "Metal");
        CylinderLying("Drum", m, mc + Vector3.up * .95f, .45f, .9f, 0, "Cone");
        CylinderLying("Wheel L", m, mc + new Vector3(-.35f, .25f, -.4f), .25f, .1f, 90, "Tyre");
        CylinderLying("Wheel R", m, mc + new Vector3(.35f, .25f, -.4f), .25f, .1f, 90, "Tyre");

        var b = Group("Concrete bags", p);
        var bc = c + new Vector3(2.4f, 0, -1.3f);
        Box("Pallet", b, bc + Vector3.up * .07f, new Vector3(1.2f, .14f, 1f), "Wood");
        for (int i = 0; i < 3; i++)
            Box("Bag", b, bc + new Vector3(0, .24f + i * .18f, 0), new Vector3(1f, .17f, .55f), "Trim", collider: i == 0);
        Box("Shovel", p, c + new Vector3(-1.55f, .7f, -1.2f), new Vector3(.08f, 1.4f, .25f), "Wood",
            Quaternion.Euler(0, 0, 18), collider: false, occluder: false);
    }

    private static void Rooms()
    {
        var r = Group("Rooms 1-4");
        // Row x -8..8, z 8..12, 4 rooms of 4 m, doors on the south face. Walkway canopy z 6.5..8.
        const float z0 = 8f, z1 = 12f, h = 3f;
        Wall("Room block", r, new Vector3(0, h / 2, (z0 + z1) / 2), new Vector3(16, h, z1 - z0));
        Box("Roof", r, new Vector3(0, h + .15f, 9.25f), new Vector3(16.6f, .3f, 5.9f), "Roof", collider: false);
        Box("Walkway", r, new Vector3(0, .06f, 7.25f), new Vector3(16, .12f, 1.5f), "Sidewalk");
        for (int i = 0; i <= 4; i++)
            Cylinder("Canopy post", r, new Vector3(-8 + i * 4, 0, 6.6f), .08f, h, "Trim");

        for (int n = 1; n <= 4; n++)
        {
            float x = -8 + (n - 1) * 4 + 2.6f;
            bool broken = n == 4;
            var door = Box(broken ? $"Door {n} (damaged)" : $"Door {n}", r, new Vector3(x, 1.05f, z0 - .04f),
                new Vector3(1f, 2.1f, .08f), broken ? "Broken" : "Door", collider: false);
            if (broken)
            {
                door.transform.rotation = Quaternion.Euler(0, 0, 4);
                Box("Splintered frame", r, new Vector3(x + .55f, 1.3f, z0 - .08f), new Vector3(.12f, 1.2f, .1f), "Wood",
                    Quaternion.Euler(0, 0, -12), collider: false, occluder: false);
            }
            Box($"Window {n}", r, new Vector3(x - 1.6f, 1.5f, z0 - .04f), new Vector3(1.2f, 1f, .06f), "Window", collider: false);
            Number(n.ToString(), new Vector3(x, 2.4f, z0 - .1f), r);
        }
    }

    private static void Shed()
    {
        var s = Group("Tool shed");
        Wall("Shed", s, new Vector3(10.2f, 1.3f, 10.2f), new Vector3(3.2f, 2.6f, 3.4f));
        Box("Shed roof", s, new Vector3(10.2f, 2.75f, 10.2f), new Vector3(3.6f, .3f, 3.8f), "Roof", collider: false);
        Box("Shed door", s, new Vector3(10.2f, 1f, 8.46f), new Vector3(1.4f, 2f, .08f), "Wood", collider: false);
    }

    private static void Parking()
    {
        var p = Group("Parking");
        // Stalls on the east side, cars nose-north. Lines every 3 m from x 4.5 to 10.5.
        foreach (float x in new[] { 4.5f, 7.5f, 10.5f })
            Box("Stall line", p, new Vector3(x, .01f, -4.5f), new Vector3(.12f, .02f, 5f), "Line", collider: false);
        foreach (float x in new[] { 4.5f, 7.5f, 10.5f })
            Box("Stall line", p, new Vector3(x, .01f, 3f), new Vector3(.12f, .02f, 5f), "Line", collider: false);

        Car("Sedan (dusty, cash guest)", p, new Vector3(6f, 0, -4.5f), "Sedan", pickup: false);
        Car("Pickup", p, new Vector3(9f, 0, 3f), "Pickup", pickup: true);
    }

    private static void Car(string name, Transform parent, Vector3 at, string role, bool pickup)
    {
        var c = Group(name, parent);
        const float w = 1.85f, l = 4.6f;
        Box("Body", c, at + Vector3.up * .7f, new Vector3(w, .8f, l), role, occluder: true);
        if (pickup)
        {
            Box("Cab", c, at + new Vector3(0, 1.45f, .7f), new Vector3(w - .1f, .7f, 1.6f), role, occluder: true);
            Box("Bed rail L", c, at + new Vector3(-w / 2 + .05f, 1.25f, -1.2f), new Vector3(.1f, .3f, 2f), role, collider: false);
            Box("Bed rail R", c, at + new Vector3(w / 2 - .05f, 1.25f, -1.2f), new Vector3(.1f, .3f, 2f), role, collider: false);
        }
        else
        {
            Box("Cabin", c, at + new Vector3(0, 1.4f, -.1f), new Vector3(w - .2f, .6f, 2.3f), role, occluder: true);
        }
        foreach (var (dx, dz) in new[] { (-1f, 1.45f), (1f, 1.45f), (-1f, -1.45f), (1f, -1.45f) })
            CylinderLying("Wheel", c, at + new Vector3(dx * (w / 2 - .02f), .35f, dz), .35f, .25f, 90, "Tyre");
    }

    private static void Lamps()
    {
        var l = Group("Lights");
        Lamp(l, new Vector3(1.5f, 0, -9.6f), 14f, 4f);
        Lamp(l, new Vector3(11.4f, 0, 5.8f), 13f, 3.5f);
        // Warm light spilling from the office window and from each room's porch light.
        Point(l, "Office light", new Vector3(-8.5f, 2.6f, -6.5f), new Color(1f, .78f, .5f), 9f, 3f);
        for (int n = 1; n <= 4; n++)
            Point(l, $"Porch light {n}", new Vector3(-8 + (n - 1) * 4 + 2.6f, 2.7f, 7.4f), new Color(1f, .72f, .42f), 5f, 1.5f);
    }

    private static void Lamp(Transform parent, Vector3 at, float range, float intensity)
    {
        var g = Group("Street lamp", parent);
        Cylinder("Pole", g, at, .1f, 5.5f, "Metal");
        Box("Head", g, at + new Vector3(0, 5.5f, 0), new Vector3(.6f, .2f, .35f), "Window", collider: false);
        Point(g, "Sodium light", at + Vector3.up * 5.2f, new Color(1f, .70f, .38f), range, intensity);
    }

    private static void Point(Transform parent, string name, Vector3 at, Color color, float range, float intensity)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.position = at;
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        nightLights.Add(light);
    }

    private static void Bounds()
    {
        var b = Group("Bounds");
        Wall("Low wall west", b, new Vector3(-12.15f, .5f, -2f), new Vector3(.3f, 1f, 4f));
        Wall("Low wall west (north)", b, new Vector3(-12.15f, .5f, 8.5f), new Vector3(.3f, 1f, 7f));
        Wall("Low wall east", b, new Vector3(12.15f, .5f, 1f), new Vector3(.3f, 1f, 22f));
        foreach (var (c, s) in new[] {
                     (new Vector3(0, 3, -18.5f), new Vector3(40, 6, 1)), (new Vector3(0, 3, 12.5f), new Vector3(40, 6, 1)),
                     (new Vector3(-12.6f, 3, -3), new Vector3(1, 6, 32)), (new Vector3(12.6f, 3, -3), new Vector3(1, 6, 32)) })
        {
            var wall = new GameObject("Invisible edge") { layer = 2 }.AddComponent<BoxCollider>();
            wall.transform.SetParent(b, false);
            wall.transform.localPosition = c;
            wall.size = s;
        }
    }

    private static void Labels()
    {
        var g = Group("Area labels (blockout)");
        Label("OFFICE", new Vector3(-8.5f, 3.8f, -6.5f), g);
        Label("ICE / VENDING", new Vector3(-10.5f, 3.4f, 2.5f), g);
        Label("PIPE PIT", new Vector3(PitCentre.x, 2.2f, PitCentre.y), g);
        Label("TOOL SHED", new Vector3(10.2f, 3.4f, 10.2f), g);
        Label("PARKING", new Vector3(7.5f, 2.6f, -1f), g);
    }

    private static void Walker()
    {
        var player = new GameObject("Blockout walker (player capsule)");
        player.transform.position = new Vector3(-4f, .05f, -8.6f);
        var motor = player.AddComponent<CharacterController>();
        motor.height = 1.8f;
        motor.center = Vector3.up * .9f;
        motor.radius = .35f;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(player.transform, false);
        body.transform.localPosition = Vector3.up * .9f;
        body.transform.localScale = new Vector3(.7f, .9f, .7f);
        body.GetComponent<Renderer>().sharedMaterial = Mats["Player"];

        var cam = new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.nearClipPlane = .1f;
        cam.farClipPlane = 200;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.gameObject.AddComponent<AudioListener>();
        cam.transform.SetPositionAndRotation(new Vector3(0, 14, -20), Quaternion.Euler(52, 0, 0));

        var walker = player.AddComponent<MotelBlockoutWalker>();
        walker.view = cam;
        cam.fieldOfView = walker.fieldOfView;
    }

    // ---------------------------------------------------------------- helpers

    private static void Label(string text, Vector3 at, Transform parent)
    {
        var go = new GameObject($"Label: {text}");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(52, 0, 0));
        var mesh = go.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.characterSize = .06f;
        mesh.fontSize = 48;
        mesh.color = new Color(.95f, .92f, .85f);
        mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
    }

    private static void Number(string text, Vector3 at, Transform parent)
    {
        var go = new GameObject($"Room number {text}");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var mesh = go.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.characterSize = .05f;
        mesh.fontSize = 64;
        mesh.color = new Color(.95f, .85f, .6f);
        mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
    }

    private static Transform Group(string name, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent ? parent : root, false);
        return go.transform;
    }

    private static GameObject Wall(string name, Transform parent, Vector3 centre, Vector3 size)
        => Box(name, parent, centre, size, "Wall", occluder: true);

    private static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, string role,
        bool collider = true, bool occluder = false, float yaw = 0)
        => Box(name, parent, centre, size, role, Quaternion.Euler(0, yaw, 0), collider, occluder);

    private static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, string role,
        Quaternion rotation, bool collider, bool occluder)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(centre, rotation);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Mats[role];
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (occluder && occluderLayer >= 0) go.layer = occluderLayer;
        return go;
    }

    private static GameObject Cylinder(string name, Transform parent, Vector3 baseCentre, float radius, float height, string role)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = baseCentre + Vector3.up * height / 2;
        go.transform.localScale = new Vector3(radius * 2, height / 2, radius * 2);
        go.GetComponent<Renderer>().sharedMaterial = Mats[role];
        return go;
    }

    private static void CylinderLying(string name, Transform parent, Vector3 centre, float radius, float length, float yaw, string role)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(centre, Quaternion.Euler(0, yaw, 90));
        go.transform.localScale = new Vector3(radius * 2, length / 2, radius * 2);
        go.GetComponent<Renderer>().sharedMaterial = Mats[role];
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static void BuildMaterials()
    {
        Mats.Clear();
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(MaterialFolder).Replace('\\', '/'), Path.GetFileName(MaterialFolder));
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        foreach (var (role, color, isUnlit) in Roles)
        {
            string path = $"{MaterialFolder}/MB_{role}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(isUnlit ? unlit : lit); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = isUnlit ? unlit : lit;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .08f);
            EditorUtility.SetDirty(mat);
            Mats[role] = mat;
        }
        AssetDatabase.SaveAssets();
    }
}
