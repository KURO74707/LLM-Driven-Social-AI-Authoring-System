using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TeamBuilding.Social;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = System.Random;

/// <summary>
/// Builds the island grey box (layout v2, Dec 20: ~140 x 100 m with jungle, lagoon and north beach) as a test scene.
/// Main surface uses the Gridbox Prototype Materials "Grey1" texture; other Gridbox colours mark what matters.
/// Import the Gridbox package from the Asset Store first; without it the builder falls back to flat colours.
/// World axes: +X east, +Z north, 1 unit = 1 m. Coordinates match level-design/island-layout-v2.png.
///
/// The Day 1 build lifts the gameplay rig out of Island_Day1.unity (GameSession with the LLM director, company app
/// and perception; the player; the four NPCs; the crate job and its tide; the clue pickups) and drops it onto the
/// grey box, keeping each object's height above the ground. Island_Day1.unity itself is never saved or changed.
/// </summary>
public static class IslandGreyboxBuilder
{
    private const string ScenePath = "Assets/TeamBuilding/Scenes/Island_Greybox.unity";
    private const string MaterialFolder = "Assets/TeamBuilding/Art/Greybox";
    private const string ControlsPath = "Assets/TeamBuilding/Input/TeamBuilding.inputactions";
    private const string DayOnePath = "Assets/TeamBuilding/Scenes/Island_Day1.unity";
    private const string NavMeshPath = "Assets/TeamBuilding/Scenes/Island_Greybox_NavMesh.asset";
    private const float MetresPerTile = 1f;   // one texture repeat per metre, on every face
    private const float RidgeTop = 6f;

    // Role -> Gridbox texture/material name tokens (first match wins) and a flat fallback colour.
    private static readonly (string role, string[] tokens, Color fallback, bool unlit)[] Roles =
    {
        ("Ground",    new[] { "grey1", "gray1" },                     new Color(.60f, .60f, .60f), false),
        ("Sand",      new[] { "grey2", "gray2", "light" },            new Color(.75f, .75f, .73f), false),
        ("Cliff",     new[] { "grey3", "gray3", "dark" },             new Color(.42f, .42f, .42f), false),
        ("Cover",     new[] { "grey4", "gray4", "grey3", "dark" },    new Color(.30f, .30f, .30f), false),
        ("Path",      new[] { "white", "grey2", "light" },            new Color(.88f, .88f, .86f), false),
        ("Sea",       new[] { "blue3", "blue2", "blue" },             new Color(.28f, .48f, .70f), false),
        ("Lagoon",    new[] { "cyan", "blue2" },                      new Color(.45f, .75f, .85f), false),
        ("Water",     new[] { "blue1", "blue" },                      new Color(.20f, .45f, .85f), false),
        ("Food",      new[] { "orange" },                             new Color(.95f, .55f, .15f), false),
        ("Firewood",  new[] { "brown" },                              new Color(.50f, .30f, .15f), false),
        ("Materials", new[] { "yellow" },                             new Color(.95f, .85f, .25f), false),
        ("KeyItem",   new[] { "magenta", "pink" },                    new Color(.90f, .20f, .70f), false),
        ("Clue",      new[] { "red" },                                new Color(.85f, .20f, .15f), false),
        ("Talk",      new[] { "green1", "green" },                    new Color(.30f, .75f, .35f), false),
        ("Canopy",    new[] { "olive", "green3", "green2" },          new Color(.40f, .45f, .22f), false),
        ("Private",   new[] { "purple", "violet" },                   new Color(.60f, .35f, .85f), false),
        ("Ring",      Array.Empty<string>(),                          new Color(.90f, .25f, .20f), true),
        ("RingFar",   Array.Empty<string>(),                          new Color(.95f, .65f, .30f), true),
    };

    private static readonly Dictionary<string, Material> Mats = new();
    private static int occluderLayer;
    private static Transform root;
    private static GameObject overlays;
    private static bool withGame;

    [MenuItem("Team Building/Build Island Grey Box (Day 1 gameplay)")]
    public static void BuildWithGame() => Build(true);

    [MenuItem("Team Building/Build Island Grey Box (walk only)")]
    public static void BuildWalkOnly() => Build(false);

    private static void Build(bool game)
    {
        withGame = game;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Application.isBatchMode && File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Island grey box",
                $"{ScenePath} already exists. Rebuild it from scratch?", "Rebuild", "Cancel")) return;

        occluderLayer = LayerMask.NameToLayer("Occluder");
        if (occluderLayer < 0) Debug.LogWarning("[GREYBOX] No 'Occluder' layer; sight lines will ignore cover.");
        BuildMaterials(out int fromGridbox);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rig = withGame ? ImportDayOne(scene) : null;
        if (withGame && rig == null) return;
        root = new GameObject("Island grey box").transform;
        overlays = new GameObject("Level-test overlays (F4)");

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.55f, .55f, .58f);

        Terrain();
        Ridge();
        Camp();
        Beach();
        Woods();
        Talks();
        Spots();
        AssignLayers();
        if (rig != null) PlaceDayOne(rig);
        else Rig();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log($"[GREYBOX] Built {ScenePath}. {fromGridbox}/{Roles.Count(r => !r.unlit)} materials use Gridbox textures" +
                  (fromGridbox == 0 ? " (package not found: flat colours). Import Gridbox Prototype Materials and rebuild." : ".") +
                  (withGame ? " Day 1 gameplay is in: start LM Studio, then press Play." : " Press Play to walk it.") +
                  " F3 test panel, F4 rings + stand-ins, F5 stopwatch.");
    }

    // ---------------------------------------------------------------- layout

    private static void Terrain()
    {
        var t = Group("Terrain");
        Box("Sand", t, new Vector3(0, -1, 15), new Vector3(140, 2, 100), "Sand");              // x -70..70, z -35..65, top y 0
        Box("Sea", t, new Vector3(0, -1.4f, 15), new Vector3(500, .2f, 500), "Sea", collider: false);
        Box("Grass", t, new Vector3(-9, .025f, 25), new Vector3(110, .05f, 62), "Ground");      // x -64..46, z -6..56
        Box("Lagoon (shallow, wade in)", t, new Vector3(58.5f, .05f, 5.5f), new Vector3(21, .06f, 37), "Lagoon", collider: false);
        Label("LAGOON", new Vector3(58, 4, 14), 1.6f);
        if (!withGame) Box("Tide line", t, new Vector3(-2, .03f, -29), new Vector3(88, .06f, .4f), "Water", collider: false);
        // Invisible walls at the shore so testers can't walk off the island.
        foreach (var (c, s) in new[] {
                     (new Vector3(0, 5, -35.5f), new Vector3(142, 10, 1)), (new Vector3(0, 5, 65.5f), new Vector3(142, 10, 1)),
                     (new Vector3(-70.5f, 5, 15), new Vector3(1, 10, 102)), (new Vector3(70.5f, 5, 15), new Vector3(1, 10, 102)) })
        {
            var wall = new GameObject("Shore wall") { layer = 2 }.AddComponent<BoxCollider>();   // Ignore Raycast
            wall.transform.SetParent(t, false);
            wall.transform.localPosition = c;
            wall.size = s;
        }
        // Paths (pale strips), same routes as the map.
        var paths = new List<Vector2[]>
        {
            new[] { V(-6, 6), V(-20, 12), V(-32, 18), V(-38, 20) },   // camp -> spring
            new[] { V(6, 8), V(18, 14), V(28, 20), V(35, 23) },       // camp -> grove
            new[] { V(0, 1), V(0, -12) },                             // camp -> beach
            new[] { V(4, -12), V(18, -8), V(29, -3) },                // beach -> log pile
            new[] { V(32, 1), V(34, 12), V(36, 21) },                 // log pile -> grove
            new[] { V(-4, -13), V(-24, -14) },                        // beach -> driftwood
            new[] { V(-27, -16), V(-36, -25) },                       // driftwood -> tide pools
            new[] { V(4, -15), V(20, -20), V(31, -24) },              // beach -> dock
            new[] { V(10, 7), V(30, 9), V(48, 6) },                   // camp -> lagoon
            new[] { V(-38, 24), V(-36, 34), V(-24, 40) },             // west pass: spring -> vines
            new[] { V(-24, 40), V(-12, 44), V(4, 47), V(18, 46) },    // jungle trail
            new[] { V(36, 28), V(32, 36), V(18, 46) },                // east pass: grove -> fruit trees
            new[] { V(18, 46), V(28, 51) },                           // fruit trees -> deadfall
            new[] { V(-12, 44), V(-22, 50), V(-34, 54) },             // stream -> fisherman's hut
            new[] { V(4, 47), V(4, 58) },                             // jungle -> north beach
            new[] { V(-40, 18), V(-52, 10), V(-56, 6) },              // spring -> west deadfall
            new[] { V(13, 41), V(8, 45) },                            // lookout north ramp -> trail
        };
        int n = 0;
        foreach (var path in paths)
            for (int i = 0; i + 1 < path.Length; i++)
                Strip($"Path {++n}", t, path[i], path[i + 1], .06f, 2.4f, "Path");
    }

    private static void Ridge()
    {
        var t = Group("Ridge and lookout");
        Box("Ridge", t, new Vector3(0, RidgeTop / 2, 26.5f), new Vector3(60, RidgeTop, 9), "Cliff", occluder: true);   // x -30..30, z 22..31
        Box("Lookout", t, new Vector3(0, RidgeTop / 2, 20), new Vector3(12, RidgeTop, 4), "Cliff", occluder: true);    // juts out toward camp
        Box("Lookout floor", t, new Vector3(0, RidgeTop + .03f, 23), new Vector3(12, .06f, 10), "Path", collider: false);
        Ramp("Lookout ramp", t, new Vector3(0, 0, 7.5f), new Vector3(0, RidgeTop, 18), 4, "Path");
        // Back path: along the ridge top, then down behind the spring boulders.
        Strip("Ridge back path", t, V(-5, 28.5f), V(-29, 29.5f), RidgeTop + .06f, 2, "Private");
        Ramp("Ridge back ramp", t, new Vector3(-29.5f, RidgeTop, 30), new Vector3(-43, 0, 31), 3, "Private");
        // North ramp: the lookout is also a shortcut down into the jungle.
        Strip("Ridge north path", t, V(4, 27), V(12, 30), RidgeTop + .06f, 2, "Path");
        Ramp("Lookout north ramp", t, new Vector3(12.5f, RidgeTop, 30.5f), new Vector3(13, 0, 41), 3, "Path");
        Cylinder("Anchor tree", t, new Vector3(0, RidgeTop, 27.5f), .45f, 6, "Cover", occluder: true);
        // Railing with a gap where the ramp arrives.
        Box("Lookout railing W", t, new Vector3(-4.25f, RidgeTop + .5f, 18.2f), new Vector3(3.5f, 1, .2f), "Cover");
        Box("Lookout railing E", t, new Vector3(4.25f, RidgeTop + .5f, 18.2f), new Vector3(3.5f, 1, .2f), "Cover");
        Box("Ledge (Greg fell here)", t, new Vector3(-4, RidgeTop + .03f, 18.6f), new Vector3(2.5f, .08f, .6f), "Clue", collider: false);
        Label("LOOKOUT (6 m up)", new Vector3(0, RidgeTop + 4, 23), 1.4f);
    }

    private static void Camp()
    {
        var t = Group("Camp");
        Box("Camp clearing", t, new Vector3(0, .07f, 5.5f), new Vector3(22, .04f, 9), "Path", collider: false);
        foreach (int x in new[] { -8, 8 })
            foreach (int z in new[] { 2, 5, 8 })
                Box($"Tent {(x < 0 ? "W" : "E")}{z}", t, new Vector3(x, .8f, z), new Vector3(2.6f, 1.6f, 2.4f), "Sand", occluder: true);
        Cylinder("Firepit", t, new Vector3(3, 0, 5), 1, .4f, "Food");
        // Privacy rocks behind the west tents, with a peek gap at z ~ 2.
        Box("Privacy rock N", t, new Vector3(-13.5f, 1.5f, 4.8f), new Vector3(2.5f, 3, 4), "Cover", occluder: true, yaw: 8);
        Box("Privacy rock S", t, new Vector3(-13.5f, 1.3f, -.4f), new Vector3(2.5f, 2.6f, 3), "Cover", occluder: true, yaw: -10);
        Label("CAMP", new Vector3(0, 4, 5), 1.6f);
    }

    private static void Beach()
    {
        var t = Group("Beach and shore");
        // Day 1 job and C2.
        if (!withGame)   // the Day 1 build brings the real crate job and the C2 pickup
        {
            Box("Supply crate", t, new Vector3(0, .5f, -23), Vector3.one, "Materials");
            Box("C2 Greg's bag", t, new Vector3(4, .2f, -22), new Vector3(.6f, .4f, .4f), "Clue");
        }
        Label("Crate + tide (Day 1)\nC2 Greg's bag", new Vector3(2, 2.5f, -23), .8f, testOnly: true);
        // Day 2 SOS site.
        for (int i = 0; i < 3; i++)
            Box($"SOS slot {"SOS"[i]}", t, new Vector3(-5 + 5 * i, .04f, -14), new Vector3(3, .04f, 4), "Path", collider: false);
        Label("SOS site (Day 2)", new Vector3(0, 2, -14), .9f, testOnly: true);
        // Dock and wrecked boat.
        Box("Dock", t, new Vector3(31.5f, .25f, -31), new Vector3(3, .3f, 12), "Sand");
        Box("Wrecked boat", t, new Vector3(39.5f, .7f, -28.5f), new Vector3(6, 1.4f, 2.8f), "Cover", occluder: true, yaw: -15);
        Label("Dock + wrecked boat", new Vector3(35, 3, -29), .9f);
        // Driftwood beach (T4) and its single rock.
        Box("T4 cover rock", t, new Vector3(-31, 1.1f, -9), new Vector3(3, 2.2f, 3), "Cover", occluder: true, yaw: 25);
        for (int i = 0; i < 4; i++)
            CylinderLying($"Driftwood {i + 1}", t, new Vector3(-27 + i * 1.6f, .25f, -16.5f - (i % 2)), .25f, 3, 20 + 35 * i, "Firewood");
        // Tide pools.
        foreach (var (p, s) in new[] { (V(-39, -28), V(3, 2)), (V(-35.5f, -29), V(2, 1.5f)), (V(-41, -25), V(2, 2)) })
            Box("Tide pool", t, new Vector3(p.x, .03f, p.y), new Vector3(s.x, .06f, s.y), "Water", collider: false);
        Box("Tide pool rocks", t, new Vector3(-43, .8f, -27), new Vector3(2.5f, 1.6f, 3), "Cover", occluder: true, yaw: 30);
        // Wreck debris.
        var rnd = new Random(7);
        for (int i = 0; i < 6; i++)
            Box($"Debris {i + 1}", t, new Vector3(22 + (float)rnd.NextDouble() * 5, .3f, -23 + (float)rnd.NextDouble() * 4),
                new Vector3(.6f + (float)rnd.NextDouble(), .6f, .5f + (float)rnd.NextDouble()), "Materials", yaw: rnd.Next(0, 90));
    }

    private static void Woods()
    {
        var t = Group("Woods (cover)");
        // Grove: dense, teaches sneaking. Keep the clearing and the log pile path open.
        Scatter(t, "Grove tree", new Rect(27, 9, 18, 21), 2.6f, 34, 11, p =>
            Vector2.Distance(p, V(36, 24)) > 5 && DistanceToSegment(p, V(30, 9), V(48, 6)) > 2 && DistanceToSegment(p, V(36, 28), V(32, 36)) > 2 && !(p.x < 31.5f && p.y > 21) && DistanceToSegment(p, V(32, 1), V(36, 21)) > 2 && DistanceToSegment(p, V(28, 20), V(35, 23)) > 2);
        // East forest edge behind the log pile and Alex's stash.
        Scatter(t, "East tree", new Rect(37, -10, 9, 18), 2.8f, 16, 12, p =>
            DistanceToSegment(p, V(30, 9), V(48, 6)) > 2 && Vector2.Distance(p, V(31, -2)) > 4.5f && Vector2.Distance(p, V(35, -1)) > 2.5f);
        // West woods: the sneak route down to the driftwood beach.
        Scatter(t, "West tree", new Rect(-66, -3, 35, 17), 2.8f, 50, 13, p =>
            DistanceToSegment(p, V(-32, 18), V(-20, 12)) > 2 && Vector2.Distance(p, V(-56, 6)) > 4 &&
            DistanceToSegment(p, V(-40, 18), V(-52, 10)) > 2 && DistanceToSegment(p, V(-52, 10), V(-56, 6)) > 2);
        // Jungle interior north of the ridge: dense, with clearings at each resource and open trails between them.
        var clearings = new[] { V(-12, 44), V(18, 46), V(-24, 40), V(28, 51), V(-36.5f, 55.5f), V(13, 41), V(4, 52) };
        var trails = new[] { (V(-36, 34), V(-24, 40)), (V(-24, 40), V(-12, 44)), (V(-12, 44), V(4, 47)), (V(4, 47), V(18, 46)),
                             (V(32, 36), V(18, 46)), (V(18, 46), V(28, 51)), (V(-12, 44), V(-22, 50)), (V(-22, 50), V(-34, 54)),
                             (V(4, 47), V(4, 58)), (V(13, 41), V(8, 45)), (V(-20, 52), V(-2, 36)) };
        Scatter(t, "Jungle tree", new Rect(-50, 33, 96, 22), 2.6f, 230, 14, p =>
            clearings.All(c => Vector2.Distance(p, c) > 4.5f) && trails.All(s => DistanceToSegment(p, s.Item1, s.Item2) > 2));
        // Palms along the north beach.
        foreach (var x in new[] { -6f, 0, 8, 14, -14 })
            Cylinder("Palm", t, new Vector3(x, 0, 59 + Mathf.Abs(x) % 3), .3f, 5, "Cover", occluder: true);
        // Bushes: chest-high cover along the intended sneak routes.
        foreach (var p in new[] { V(42, 14), V(40, 19), V(33, 27), V(39, 4), V(40, -4), V(-36, -5), V(-33, -7), V(-11, 11), V(-15, 8.5f) })
            Box("Bush", t, new Vector3(p.x, .9f, p.y), new Vector3(2, 1.8f, 2), "Cover", occluder: true, yaw: (p.x * 13) % 90);
    }

    private static readonly (string id, string label, Vector2 centre, Vector2 facing, string a, string b)[] TalkLayout =
    {
        ("T1", "T1 Spring (Day 1)",           V(-40, 22),   V(6, -4),  "Priya",  "Morgan"),
        ("T2", "T2 Coconut grove (Day 1)",    V(36, 24),    V(-6, -3), "Sam",    "Alex"),
        ("T3", "T3 Log pile (Day 2)",         V(31, -2),    V(-6, -4), "Alex",   "Priya"),
        ("T4", "T4 Driftwood beach (Day 2)",  V(-26, -14),  V(1, 0),   "Morgan", "Sam"),
        ("T5", "T5 Behind the tents (night)", V(-17, 3),    V(1, 0),   "Alex",   "Morgan"),
    };

    private static void Talks()
    {
        Physics.SyncTransforms();   // the earshot rings raycast onto the geometry built so far
        var t = Group("Overheard talks");
        overlays.transform.SetParent(t, false);
        var rings = Group("Earshot rings", overlays.transform);
        foreach (var talk in TalkLayout)
        {
            var spot = new GameObject(talk.label).AddComponent<GreyboxTalkSpot>();
            spot.talkId = talk.id;
            spot.label = talk.label;
            spot.transform.SetParent(t, false);
            spot.transform.localPosition = new Vector3(talk.centre.x, 0, talk.centre.y);

            var forward = new Vector3(talk.facing.x, 0, talk.facing.y).normalized;
            var side = Vector3.Cross(Vector3.up, forward);
            StandIn(talk.id, talk.a, spot.transform.position - side * .7f, forward, overlays.transform);
            StandIn(talk.id, talk.b, spot.transform.position + side * .7f, forward, overlays.transform);
            Label($"{talk.label}\n{talk.a} + {talk.b}", spot.transform.position + Vector3.up * 3.2f, .8f)
                .SetParent(overlays.transform, true);

            Ring($"{talk.id} clear 8 m", rings, spot.transform.position, 8, "Ring");
            Ring($"{talk.id} muffled 14 m", rings, spot.transform.position, 14, "RingFar");
        }
    }

    private static void Spots()
    {
        var t = Group("Forage, clues and pull-aside spots");
        Forage(t, "spring", "Spring (water)", new Vector3(-37.5f, 0, 19.5f), "Water");
        Box("Spring pool", t, new Vector3(-37.5f, .04f, 18), new Vector3(4, .08f, 3), "Water", collider: false);
        Box("Spring boulders", t, new Vector3(-44, 1.5f, 26), new Vector3(3.5f, 3, 3), "Cover", occluder: true, yaw: 20);
        Box("Spring boulder 2", t, new Vector3(-46, 1, 23.5f), new Vector3(2.2f, 2, 2.4f), "Cover", occluder: true, yaw: -15);
        Forage(t, "coconut_grove", "Coconut grove (food)", new Vector3(37.5f, 0, 26.5f), "Food");
        Forage(t, "tide_pools", "Tide pools (food)", new Vector3(-38, 0, -26), "Food");
        Forage(t, "wreck_debris", "Wreck debris (materials)", new Vector3(24, 0, -19), "Materials");
        Forage(t, "driftwood", "Driftwood (firewood)", new Vector3(-24.5f, 0, -16.5f), "Firewood");
        Forage(t, "lookout_rope", "Lookout rope (materials)", new Vector3(2.5f, RidgeTop, 25), "Materials", 1, false);

        // Layout v2: more sources per supply, spread so the morning split sends people far apart.
        Forage(t, "rain_tarps", "Rain tarps (water, small)", new Vector3(10, 0, 11.5f), "Water", 1);
        Box("Rain tarp", t, new Vector3(11.5f, 1.6f, 12), new Vector3(2.4f, .05f, 2), "Water", collider: false, yaw: 10);
        Forage(t, "jungle_stream", "Jungle stream (water)", new Vector3(-10, 0, 45), "Water");
        Strip("Stream 1", t, V(-20, 52), V(-12, 44), .05f, 2, "Water");
        Strip("Stream 2", t, V(-12, 44), V(-2, 36), .05f, 2, "Water");
        Forage(t, "fruit_trees", "Fruit trees (food)", new Vector3(18, 0, 46), "Food");
        foreach (var p in new[] { V(16, 48.5f), V(20.5f, 47.5f), V(19, 43.5f) })
        {
            Cylinder("Fruit tree", t, new Vector3(p.x, 0, p.y), .3f, 3, "Cover", occluder: true);
            Box("Fruit", t, new Vector3(p.x, 3.4f, p.y), new Vector3(1.8f, 1.2f, 1.8f), "Food", collider: false);
        }
        Forage(t, "lagoon_fishing", "Lagoon fishing (food, 2 people)", new Vector3(50, 0, 5), "Food", 0);
        Box("Fishing rock", t, new Vector3(52.5f, .4f, 5), new Vector3(2, .8f, 2), "Cover", occluder: true, yaw: 15);
        Forage(t, "wreck_cans", "Wreck: canned food (food, finite)", new Vector3(41.5f, 0, -25), "Food", 4, false);
        Forage(t, "west_deadfall", "West deadfall (firewood)", new Vector3(-56, 0, 6), "Firewood");
        Forage(t, "jungle_deadfall", "Jungle deadfall (firewood)", new Vector3(28, 0, 51), "Firewood");
        for (int i = 0; i < 3; i++)
        {
            CylinderLying($"West deadfall log {i + 1}", t, new Vector3(-57.5f + i, .3f, 8 + i * .7f), .3f, 3, 30 + 40 * i, "Firewood");
            CylinderLying($"Jungle deadfall log {i + 1}", t, new Vector3(29.5f - i, .3f, 49 + i * .7f), .3f, 3, 70 + 40 * i, "Firewood");
        }
        Forage(t, "vines", "Vines (materials)", new Vector3(-24, 0, 40), "Materials");
        Forage(t, "palm_fronds", "Palm fronds (materials)", new Vector3(4, 0, 59), "Materials");
        Label("JUNGLE", new Vector3(0, 7, 44), 1.6f);

        // Fisherman's hut: far north-west, the most private spot; holds the fishing line and flare gun.
        var hut = Group("Fisherman's hut", t);
        Box("Hut wall N", hut, new Vector3(-36.5f, 1.25f, 58), new Vector3(7, 2.5f, .3f), "Firewood", occluder: true);
        Box("Hut wall W", hut, new Vector3(-40, 1.25f, 55.5f), new Vector3(.3f, 2.5f, 5), "Firewood", occluder: true);
        Box("Hut wall E", hut, new Vector3(-33, 1.25f, 55.5f), new Vector3(.3f, 2.5f, 5), "Firewood", occluder: true);
        Box("Hut wall S (left of door)", hut, new Vector3(-38.25f, 1.25f, 53), new Vector3(3.5f, 2.5f, .3f), "Firewood", occluder: true);
        Box("Hut wall S (right of door)", hut, new Vector3(-33.75f, 1.25f, 53), new Vector3(1.5f, 2.5f, .3f), "Firewood", occluder: true);
        Box("Hut roof", hut, new Vector3(-36.5f, 2.65f, 55.5f), new Vector3(7.6f, .3f, 5.6f), "Cliff", occluder: true);
        Label("Fisherman's hut", new Vector3(-36.5f, 4.5f, 55.5f), 1f);

        // One-off key items (not quota).
        KeyItem(t, "fishermans_hut", "fishing_line + flare_gun", "Fishing line + flare gun", new Vector3(-38.5f, .9f, 57));
        KeyItem(t, "wrecked_boat", "first_aid_kit", "First-aid kit", new Vector3(40, 1.6f, -28.5f));
        KeyItem(t, "snack_stash", "radio_battery", "Radio battery (hidden in Alex's stash)", new Vector3(35.6f, .9f, -1.2f));

        // Day 2 log pile and Alex's private stash (C3).
        for (int i = 0; i < 3; i++)
            CylinderLying($"Log {i + 1}", t, new Vector3(28.5f, .3f + i * .55f, -3 + i * .2f), .3f, 3.5f, 90, "Materials");
        Box("snack_stash (Alex's stash, tarp)", t, new Vector3(35, .4f, -1), new Vector3(1.6f, .8f, 1.2f), "Food");
        Box("C3 multitool", t, new Vector3(35, .85f, -1), new Vector3(.3f, .1f, .15f), "Clue");
        Label("Alex's stash (private)\nC3 multitool", new Vector3(35, 2.4f, -1), .7f, testOnly: true);

        // Pull-aside spots: pick your risk.
        PullAside(t, "Pull-aside: behind the tents (close, easy to be seen)", new Vector3(-18, 0, 7.5f));
        PullAside(t, "Pull-aside: lookout (can't be heard, everyone sees you)", new Vector3(-3, RidgeTop, 26));
        PullAside(t, "Pull-aside: tide pools (hidden, far from the job)", new Vector3(-36, 0, -24));
        PullAside(t, "Pull-aside: fisherman's hut (most private, farthest)", new Vector3(-36.5f, 0, 55));
    }

    private static void Rig()
    {
        var player = new GameObject("Grey box walker");
        player.transform.position = new Vector3(0, .1f, 3);
        player.transform.rotation = Quaternion.Euler(0, 180, 0);   // face the beach
        var motor = player.AddComponent<CharacterController>();
        motor.height = 1.8f;
        motor.center = Vector3.up * .9f;
        motor.radius = .35f;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(player.transform, false);
        body.transform.localPosition = Vector3.up * .9f;
        body.transform.localScale = new Vector3(.7f, .9f, .7f);
        body.GetComponent<Renderer>().sharedMaterial = Mats["Path"];

        var cam = new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.nearClipPlane = .1f;
        cam.farClipPlane = 400;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.62f, .70f, .76f);
        cam.gameObject.AddComponent<AudioListener>();

        var walker = player.AddComponent<GreyboxWalker>();
        walker.view = cam;
        walker.controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
        if (!walker.controls) Debug.LogError($"[GREYBOX] Missing input actions at {ControlsPath}.");

        var hud = new GameObject("Grey box test HUD").AddComponent<GreyboxTestHud>();
        hud.player = walker.transform;
        hud.overlays = overlays;
    }

    // ---------------------------------------------------------------- Day 1 gameplay

    private sealed class DayOneRig
    {
        public readonly List<GameObject> roots = new();
        public readonly Dictionary<GameObject, float> heightAboveGround = new();
        public GameSession session;
    }

    /// <summary>
    /// Opens Island_Day1 next to the new scene, finds every root that carries gameplay (and everything those
    /// scripts reference), records how high each sits above the Day 1 ground, then moves them into the grey box
    /// and closes Island_Day1 without saving.
    /// </summary>
    private static DayOneRig ImportDayOne(Scene target)
    {
        if (!File.Exists(DayOnePath))
        {
            Debug.LogError($"[GREYBOX] {DayOnePath} not found; can't bring in the Day 1 gameplay.");
            return null;
        }
        var day = EditorSceneManager.OpenScene(DayOnePath, OpenSceneMode.Additive);
        var rig = new DayOneRig();
        var gameplay = new[] { typeof(GameSession), typeof(PlayerController), typeof(NpcBody), typeof(EvidencePickup), typeof(CrateJob) };
        var queue = new Queue<GameObject>(day.GetRootGameObjects().Where(r => gameplay.Any(t => r.GetComponentInChildren(t, true))));
        // Pull in whatever the gameplay scripts point at (camera, crate drop point, tide...), transitively.
        while (queue.Count > 0)
        {
            var go = queue.Dequeue();
            if (rig.roots.Contains(go)) continue;
            rig.roots.Add(go);
            foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!behaviour) continue;
                var it = new SerializedObject(behaviour).GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || !it.objectReferenceValue) continue;
                    var other = it.objectReferenceValue switch { GameObject g => g, Component c => c.gameObject, _ => null };
                    if (other && other.scene == day && !rig.roots.Contains(other.transform.root.gameObject))
                        queue.Enqueue(other.transform.root.gameObject);
                }
            }
        }
        rig.session = rig.roots.Select(r => r.GetComponentInChildren<GameSession>(true)).FirstOrDefault(s => s);
        if (!rig.session)
        {
            Debug.LogError("[GREYBOX] No GameSession in Island_Day1; can't bring in the Day 1 gameplay.");
            EditorSceneManager.CloseScene(day, true);
            return null;
        }

        Physics.SyncTransforms();
        foreach (var go in rig.roots.Where(Grounded))
            if (Ground(go.transform.position, rig.roots, out float y))
                rig.heightAboveGround[go] = go.transform.position.y - y;

        foreach (var go in rig.roots) SceneManager.MoveGameObjectToScene(go, target);
        EditorSceneManager.CloseScene(day, true);
        Debug.Log($"[GREYBOX] Brought in from Day 1: {string.Join(", ", rig.roots.Select(r => r.name))}");
        return rig;
    }

    private static void PlaceDayOne(DayOneRig rig)
    {
        // Same x/z as Day 1 (camp, shore and lookout didn't move); only the ground height changed.
        Physics.SyncTransforms();
        foreach (var pair in rig.heightAboveGround)
            if (Ground(pair.Key.transform.position, rig.roots, out float y))
            {
                var p = pair.Key.transform.position;
                pair.Key.transform.position = new Vector3(p.x, y + pair.Value, p.z);
            }

        // The tide is a flat sheet: keep it just above the sand instead of Day 1's sunken start.
        var job = rig.roots.Select(r => r.GetComponentInChildren<CrateJob>(true)).FirstOrDefault(j => j);
        if (job && job.tide && Ground(job.tide.position, rig.roots, out float shore))
            job.tide.position = new Vector3(job.tide.position.x, shore + .03f, job.tide.position.z);

        rig.session.pixelArt = false;   // keep the Gridbox colours readable
        rig.session.player.spots = root.GetComponentsInChildren<ForageSpotMarker>();
        var rope = rig.session.pickups.Single(p => p.clue.id == Evidence.CutRope);
        // Reuse the original prop only if Morgan actually brings the rope back to camp.
        rig.session.player.spots.Single(s => s.name == "lookout_rope").campPickup = rope;
        rope.transform.position = new Vector3(-3, .12f, 6);
        Label("Camp supplies (rope)", rope.transform.position + Vector3.up, .45f).SetParent(rope.transform, true);
        rope.gameObject.SetActive(false);
        EditorUtility.SetDirty(rig.session);
        foreach (var light in rig.roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)))
            if (light.type == LightType.Directional) light.enabled = false;   // the grey box has its own sun

        BakeNavMesh(rig);

        var hud = new GameObject("Grey box test HUD").AddComponent<GreyboxTestHud>();
        hud.player = rig.session.player ? rig.session.player.transform : null;
        hud.overlays = overlays;
        overlays.SetActive(false);
    }

    /// <summary>Rebakes the session's NavMeshSurface on the grey box ground into its own asset (Day 1's stays as is).</summary>
    private static void BakeNavMesh(DayOneRig rig)
    {
        var surface = rig.roots.Select(r => r.GetComponentInChildren<NavMeshSurface>(true)).FirstOrDefault(s => s);
        if (!surface)
        {
            surface = rig.session.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        }
        surface.layerMask = occluderLayer >= 0 ? 1 << occluderLayer : ~0;   // the grey box's solid geometry
        surface.navMeshData = null;
        surface.BuildNavMesh();
        if (!surface.navMeshData)
        {
            Debug.LogError("[GREYBOX] NavMesh bake failed; NPCs won't be able to walk.");
            return;
        }
        AssetDatabase.DeleteAsset(NavMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        EditorUtility.SetDirty(surface);
        foreach (var agent in rig.roots.SelectMany(r => r.GetComponentsInChildren<NavMeshAgent>(true)))
            if (!NavMesh.SamplePosition(agent.transform.position, out _, 2, NavMesh.AllAreas))
                Debug.LogWarning($"[GREYBOX] {agent.name} starts off the NavMesh at {agent.transform.position}.");
    }

    // The session object and the camera place themselves; everything else sits on the ground.
    private static bool Grounded(GameObject go) => !go.GetComponent<GameSession>() && !go.GetComponent<Camera>();

    private static bool Ground(Vector3 at, List<GameObject> ignore, out float y)
    {
        var hits = Physics.RaycastAll(at + Vector3.up * 30, Vector3.down, 80, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => !ignore.Contains(h.collider.transform.root.gameObject) && h.collider.gameObject.layer != 2)
            .OrderBy(h => h.distance).ToList();
        // Prefer the highest surface at or below the object (so a clue on the lookout lands on the lookout).
        var below = hits.Where(h => h.point.y <= at.y + .5f).ToList();
        var hit = below.Count > 0 ? below[0] : hits.LastOrDefault();
        y = hit.collider ? hit.point.y : 0;
        return hit.collider;
    }

    /// <summary>
    /// Solid geometry (anything with a collider and a renderer) goes on the Occluder layer: it blocks sight for
    /// PerceptionService and Candor, stops the camera clipping, and is what the NavMesh is baked from, like Day 1.
    /// Decoration without colliders (canopies, signs, labels, rings, stand-ins, sea) goes on Ignore Raycast.
    /// </summary>
    private static void AssignLayers()
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var solid = r.GetComponent<Collider>() && r.GetComponent<Collider>().enabled;
            r.gameObject.layer = solid && occluderLayer >= 0 ? occluderLayer : 2;
        }
    }

    // ---------------------------------------------------------------- pieces

    /// <summary>A forage marker. The object is named by its Core spot id (ForageSpot.Id) so the survival work can find it.</summary>
    private static void Forage(Transform parent, string spotId, string name, Vector3 at, string role,
        int units = 3, bool refills = true)
    {
        var t = Group(spotId, parent);
        t.position = at;
        Box("Post", t, at + Vector3.up * .5f, new Vector3(.15f, 1, .15f), "Cover", collider: false);
        var sign = Box("Sign", t, at + Vector3.up * 1.15f, new Vector3(.7f, .7f, .7f), role, collider: false);
        Label(name, at + Vector3.up * 2.2f, .6f);
        if (!withGame || units == 0) return;
        var marker = t.gameObject.AddComponent<ForageSpotMarker>();
        marker.supply = Enum.Parse<Supply>(role);
        marker.units = units;
        marker.refills = refills;
        marker.sign = sign.GetComponent<Renderer>();
        marker.emptyMaterial = Mats["Cliff"];
    }

    /// <summary>A key item marker, named "spot id / item id" to match Core KeyItems.</summary>
    private static void KeyItem(Transform parent, string spotId, string itemId, string name, Vector3 at)
    {
        Box($"{spotId} / {itemId}", parent, at, new Vector3(.5f, .35f, .4f), "KeyItem", collider: false);
        Label(name, at + Vector3.up * 1.4f, .6f, testOnly: true);
    }

    private static void PullAside(Transform parent, string name, Vector3 at)
    {
        var disc = Cylinder(name, parent, at, 1.6f, .05f, "Private");
        UnityEngine.Object.DestroyImmediate(disc.GetComponent<Collider>());
        Label(name.Replace(": ", "\n"), at + Vector3.up * 2.2f, .6f, testOnly: true);
    }

    private static void StandIn(string talkId, string npc, Vector3 at, Vector3 forward, Transform parent)
    {
        var go = new GameObject($"{talkId} {npc} (stand-in)");
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
        var s = go.AddComponent<GreyboxStandIn>();
        s.talkId = talkId;
        s.npcName = npc;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(go.transform, false);
        body.transform.localPosition = Vector3.up * .9f;
        body.transform.localScale = new Vector3(.6f, .9f, .6f);
        body.GetComponent<Renderer>().sharedMaterial = Mats["Talk"];
        UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());   // markers only: no blocking, no NavMesh
        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Facing";
        UnityEngine.Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.transform.SetParent(go.transform, false);
        nose.transform.localPosition = new Vector3(0, 1.55f, .32f);
        nose.transform.localScale = new Vector3(.25f, .12f, .25f);
        nose.GetComponent<Renderer>().sharedMaterial = Mats["Cover"];
    }

    private static void Scatter(Transform parent, string name, Rect area, float spacing, int count, int seed, Func<Vector2, bool> allowed)
    {
        var rnd = new Random(seed);
        var placed = new List<Vector2>();
        for (int tries = 0; placed.Count < count && tries < count * 40; tries++)
        {
            var p = new Vector2(area.xMin + (float)rnd.NextDouble() * area.width, area.yMin + (float)rnd.NextDouble() * area.height);
            if (!allowed(p) || placed.Any(q => Vector2.Distance(p, q) < spacing)) continue;
            placed.Add(p);
            var tree = Group($"{name} {placed.Count}", parent);
            Cylinder("Trunk", tree, new Vector3(p.x, 0, p.y), .45f, 4.5f, "Cover", occluder: true);
            Box("Canopy", tree, new Vector3(p.x, 5, p.y), new Vector3(3, 1.6f, 3), "Canopy", collider: false, yaw: rnd.Next(0, 90));
        }
    }

    private static void Ring(string name, Transform parent, Vector3 centre, float radius, string role)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(parent, false);
        const int segments = 72;
        line.positionCount = segments;
        line.loop = true;
        line.useWorldSpace = true;
        line.widthMultiplier = .12f;
        line.sharedMaterial = Mats[role];
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2 / segments;
            var p = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
            // Sit on whatever is below (beach, grass or ridge top).
            p.y = Physics.Raycast(p + Vector3.up * 20, Vector3.down, out var hit, 40) ? hit.point.y + .1f : .1f;
            line.SetPosition(i, p);
        }
    }

    private static Transform Label(string text, Vector3 at, float size, bool testOnly = false)
    {
        var go = new GameObject($"Label: {text.Split('\n')[0]}");
        go.transform.SetParent(withGame && testOnly ? overlays.transform : root.Find("Labels") ?? Group("Labels"), false);
        go.transform.position = at;
        var mesh = go.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.characterSize = .1f * size;
        mesh.fontSize = 48;
        mesh.color = Color.black;
        mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
        go.AddComponent<GreyboxLabel>();
        return go.transform;
    }

    // ---------------------------------------------------------------- geometry

    private static Transform Group(string name, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent ? parent : root, false);
        return go.transform;
    }

    private static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, string role,
        bool collider = true, bool occluder = false, float yaw = 0)
        => Box(name, parent, centre, size, role, Quaternion.Euler(0, yaw, 0), collider, occluder);

    private static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, string role,
        Quaternion rotation, bool collider, bool occluder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(centre, rotation);
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
        go.AddComponent<MeshRenderer>().sharedMaterial = Mats[role];
        if (collider) go.AddComponent<BoxCollider>().size = size;
        if (occluder && occluderLayer >= 0) go.layer = occluderLayer;
        return go;
    }

    /// <summary>A flat strip between two map points (paths), top at <paramref name="top"/>.</summary>
    private static void Strip(string name, Transform parent, Vector2 a, Vector2 b, float top, float width, string role)
    {
        var d = b - a;
        float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        var mid = (a + b) / 2;
        Box(name, parent, new Vector3(mid.x, top - .02f, mid.y), new Vector3(width, .04f, d.magnitude + width * .5f), role,
            Quaternion.Euler(0, yaw, 0), collider: false, occluder: false);
    }

    /// <summary>A walkable slab whose top surface runs from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static void Ramp(string name, Transform parent, Vector3 from, Vector3 to, float width, string role)
    {
        const float thickness = .5f;
        var rotation = Quaternion.LookRotation(to - from);
        var centre = (from + to) / 2 - rotation * Vector3.up * (thickness / 2);
        Box(name, parent, centre, new Vector3(width, thickness, (to - from).magnitude + .6f), role, rotation, collider: true, occluder: false);
    }

    private static GameObject Cylinder(string name, Transform parent, Vector3 baseCentre, float radius, float height, string role, bool occluder = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = baseCentre + Vector3.up * height / 2;
        go.transform.localScale = new Vector3(radius * 2, height / 2, radius * 2);
        go.GetComponent<Renderer>().sharedMaterial = Mats[role];
        if (occluder && occluderLayer >= 0) go.layer = occluderLayer;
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
    }

    /// <summary>Box mesh with UVs in metres, so the grid texture keeps the same scale on every face and size.</summary>
    private static Mesh BoxMesh(Vector3 size)
    {
        var h = size / 2;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var normals = new List<Vector3>();
        var tris = new List<int>();
        void Face(Vector3 n, Vector3 u, Vector3 v, float uLen, float vLen)
        {
            int i = verts.Count;
            var c = Vector3.Scale(n, h);
            var du = u * (uLen / 2);
            var dv = v * (vLen / 2);
            verts.AddRange(new[] { c - du - dv, c - du + dv, c + du + dv, c + du - dv });
            normals.AddRange(Enumerable.Repeat(n, 4));
            float su = uLen / MetresPerTile, sv = vLen / MetresPerTile;
            uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(0, sv), new Vector2(su, sv), new Vector2(su, 0) });
            tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
        Face(Vector3.down, Vector3.left, Vector3.forward, size.x, size.z);
        Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y);
        Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
        Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
        Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y);
        var mesh = new Mesh { name = $"Grey box {size.x:0.#}x{size.y:0.#}x{size.z:0.#}" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    // ---------------------------------------------------------------- materials

    /// <summary>
    /// Makes one URP material per role in Art/Greybox, using the matching Gridbox texture when the package is in
    /// the project. Our own copies keep the Gridbox assets untouched and avoid pink built-in-pipeline materials.
    /// </summary>
    private static void BuildMaterials(out int fromGridbox)
    {
        fromGridbox = 0;
        Mats.Clear();
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(MaterialFolder).Replace('\\', '/'), Path.GetFileName(MaterialFolder));

        var textures = AssetDatabase.FindAssets("t:Texture2D")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Norm(p).Contains("gridbox") || Norm(p).Contains("prototype"))
            .ToList();
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        foreach (var (role, tokens, fallback, isUnlit) in Roles)
        {
            string path = $"{MaterialFolder}/GB_{role}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(isUnlit ? unlit : lit); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = isUnlit ? unlit : lit;

            // Prefer a file named for the colour, then a folder named for it.
            var texPath = tokens.Select(tok => textures.FirstOrDefault(p => Norm(Path.GetFileNameWithoutExtension(p)).EndsWith(tok))
                                               ?? textures.FirstOrDefault(p => Norm(Path.GetFileNameWithoutExtension(p)).Contains(tok))
                                               ?? textures.FirstOrDefault(p => Norm(Path.GetDirectoryName(p)).EndsWith(tok)))
                                .FirstOrDefault(p => p != null);
            var tex = texPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null;
            if (tex)
            {
                fromGridbox++;
                SetTexture(mat, tex);
                SetColor(mat, Color.white);
                Debug.Log($"[GREYBOX] {role}: {texPath}");
            }
            else
            {
                SetTexture(mat, null);
                SetColor(mat, fallback);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .1f);
            EditorUtility.SetDirty(mat);
            Mats[role] = mat;
        }
        AssetDatabase.SaveAssets();
    }

    private static void SetTexture(Material m, Texture t)
    {
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
    }

    private static void SetColor(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    private static string Norm(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    private static Vector2 V(float x, float z) => new Vector2(x, z);

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
