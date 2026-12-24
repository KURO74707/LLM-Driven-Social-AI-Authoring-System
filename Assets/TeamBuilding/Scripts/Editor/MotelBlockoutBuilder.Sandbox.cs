using System.Linq;
using System.Collections.Generic;
using System.IO;
using MotelSandbox;
using TeamBuilding.Social.Sandbox;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Prototype v1 of the motel sandbox (Dec 21): the blockout environment plus the playable layer.
/// Over-the-shoulder player, the four NPC capsules on a baked NavMesh, the crate with Otto inside, the clues,
/// the pit fill for the pour, an LLMClient for LM Studio and the <see cref="MotelSandboxGame"/> that runs it all.
/// </summary>
public static partial class MotelBlockoutBuilder
{
    private const string SandboxScenePath = "Assets/TeamBuilding/Scenes/Motel_Sandbox.unity";
    private const string SandboxNavMeshPath = "Assets/TeamBuilding/Scenes/Motel_Sandbox_NavMesh.asset";
    private const string DefaultModel = "zai-org/glm-4.6v-flash";

    // Bram has already dragged the crate from room 4 to just in front of room 3 (the traveller's room).
    // From here it is pushed in a straight line to the pit; room 3's door is free once it has moved ~1.4 m.
    // Keep the rotated footprint on the asphalt, just clear of the raised walkway at z = 6.5 (Codex, wood crate import).
    private static readonly Vector3 CrateStart = new(2.6f, 0f, 5.67f);
    private static readonly Vector3 Room3Door = new(2.6f, 1f, 7.85f);
    private static readonly Vector3 MixerOffset = new(1.6f, 0, -.7f);

    [MenuItem("Team Building/Motel Sandbox/Build Motel Sandbox (v1 playable)")]
    public static void BuildSandbox()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Application.isBatchMode && File.Exists(SandboxScenePath) && !EditorUtility.DisplayDialog("Motel sandbox",
                $"{SandboxScenePath} already exists. Rebuild it from scratch?", "Rebuild", "Cancel")) return;

        var scene = BuildEnvironment();
        var pitCentre = new Vector3(PitCentre.x, 0, PitCentre.y);

        // The north-east cone sits on the crate's path to the pit.
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t && t.name == "Cone" && Vector3.Distance(new Vector3(t.position.x, 0, t.position.z), pitCentre + new Vector3(1.4f, 0, 1.4f)) < .2f)
                Object.DestroyImmediate(t.gameObject);

        // Leave a clear lane for both ends of the walkway as it slides south.
        foreach (Transform prop in root.Find("Pipe pit"))
            if (prop.name == "Shovel" || (prop.name == "Cone" && prop.position.x < pitCentre.x && prop.position.z < pitCentre.z))
                prop.position = new Vector3(pitCentre.x - 2.35f, prop.position.y, prop.position.z);

        ConeModels(root.Find("Pipe pit"));
        PitPropModels(root.Find("Pipe pit"), pitCentre);
        GroupModel(root.Find("Pipe pit/Concrete bags"), pitCentre + new Vector3(2.4f, 0, -1.3f), BagsFbx, BagsYaw, "Concrete bags (model)");

        // Clear the helper's side of the push route. Move the card and Mae's mixer stops with it.
        root.Find("Pipe pit/Cement mixer").position += MixerOffset;
        MixerModel(root.Find("Pipe pit/Cement mixer"), pitCentre + MixerOffset + new Vector3(2.6f, 0, 1.1f));
        KitDoorsAndCars();
        KitLayouts();
        BakeSandboxNavMesh();

        var play = Group("Sandbox (v1)");
        play.SetParent(null);
        var crate = Crate(play, pitCentre);
        var pitFill = PitFill(play, pitCentre, out var fillFrom, out var fillTo);
        Clues(play, crate.transform, pitCentre);
        KitClues(play.Find("Clues"));
        var npcs = Npcs(play, pitCentre);
        var player = SandboxPlayer();

        var llmGo = new GameObject("LLM (LM Studio)");
        var llm = llmGo.AddComponent<LLMClient>();
        var so = new SerializedObject(llm);
        var model = so.FindProperty("model");
        if (model != null && string.IsNullOrEmpty(model.stringValue)) model.stringValue = DefaultModel;
        // Allow enough tokens for both speakers and a complete structured response.
        so.FindProperty("maxTokens").intValue = 512;
        var temperature = so.FindProperty("temperature");
        if (temperature != null) temperature.floatValue = .95f; // a bit more variety in replies
        so.ApplyModifiedPropertiesWithoutUndo();

        var game = new GameObject("Motel sandbox game").AddComponent<MotelSandboxGame>();
        game.llm = llm;
        game.player = player;
        game.crate = crate;
        game.evening = Object.FindAnyObjectByType<MotelDuskCycle>();
        game.npcs = npcs;
        game.pitFill = pitFill;
        game.pitFillFrom = fillFrom;
        game.pitFillTo = fillTo;
        if (game.evening) game.evening.runClock = true;

        Directory.CreateDirectory(Path.GetDirectoryName(SandboxScenePath));
        EditorSceneManager.SaveScene(scene, SandboxScenePath);
        AssetDatabase.Refresh();
        Debug.Log($"[MOTEL SANDBOX] Built {SandboxScenePath}. Start LM Studio ({DefaultModel}), then Play. " +
                  "Mouse look, WASD, Enter talk, Shift+Enter whisper, P phone, E inspect / hold E push, Tab panel, F9 reset.");
    }

    // ---------------------------------------------------------------- NavMesh

    private static void BakeSandboxNavMesh()
    {
        var surface = new GameObject("NavMesh (motel)").AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        if (surface.navMeshData == null) { Debug.LogError("[MOTEL SANDBOX] NavMesh bake failed: NPCs won't walk."); return; }
        // CreateAsset replaces an existing bake in place, preserving its GUID even with version control offline.
        AssetDatabase.CreateAsset(surface.navMeshData, SandboxNavMeshPath);
    }

    // ---------------------------------------------------------------- crate, pit fill, clues

    private static MotelCrate Crate(Transform parent, Vector3 pitCentre)
    {
        var go = new GameObject("Crate (Otto inside)");
        go.transform.SetParent(parent, false);
        go.transform.position = CrateStart;
        go.transform.rotation = Quaternion.LookRotation(pitCentre - CrateStart);
        var box = Box("Crate box", go.transform, CrateStart + Vector3.up * .45f, new Vector3(1.2f, .9f, 1.3f), "Crate", go.transform.rotation, true, true);
        var lid = Box("Lid", go.transform, CrateStart + Vector3.up * .93f, new Vector3(1.26f, .07f, 1.36f), "Wood", go.transform.rotation, false, false);
        var model = WoodCrateModel(go.transform, out var modelLid, out float sideX);
        if (model)
        {
            // Dec 23 (Emily approved the Blender crate): the model replaces the placeholder look. The grey box keeps
            // its collider and occluder role but stops drawing; the model's own lid opens instead.
            box.GetComponent<Renderer>().enabled = false;
            Object.DestroyImmediate(lid);
            lid = modelLid ? modelLid.gameObject : model;
        }
        else
            for (int i = -1; i <= 1; i += 2)
                Box("Slat", go.transform, CrateStart + Vector3.up * .45f + go.transform.right * (i * .61f), new Vector3(.04f, .92f, 1.32f), "Wood", go.transform.rotation, false, false);

        var otto = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        otto.name = "Otto";
        Object.DestroyImmediate(otto.GetComponent<Collider>());
        otto.transform.SetParent(go.transform, false);
        otto.transform.localPosition = Vector3.up * .55f;
        otto.transform.localRotation = Quaternion.Euler(90, 0, 0);
        otto.transform.localScale = new Vector3(.55f, .55f, .55f);
        otto.GetComponent<Renderer>().sharedMaterial = Mats["Otto"];
        otto.SetActive(false);

        var obstacle = go.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = Vector3.up * .45f;
        obstacle.size = new Vector3(1.2f, .9f, 1.3f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = true;

        CrateDetails(go.transform, model ? sideX : .63f, !model);

        var crate = go.AddComponent<MotelCrate>();
        crate.stainMaterial = Mats["Stain"];
        crate.start = CrateStart;
        crate.pit = pitCentre;
        crate.dropDepth = PitDepth;
        crate.lid = lid.transform;
        crate.body = otto;
        return crate;
    }

    /// <summary>
    /// What the player can read off the crate without opening it (Dec 21, Emily): hurried, bent, mismatched nails;
    /// a fresh handwritten label "MAE - TOWER PARTS" in Rook's hand; flies over the lid.
    /// </summary>
    private static void CrateDetails(Transform crate, float sideX, bool placeholderNails)
    {
        if (placeholderNails) PlaceholderNails(crate);
        CrateLabelAndFlies(crate, sideX);
    }

    // The Blender crate (Dec 23): Blender file, FBX and textures from E:\USC\00_SideProject\models\wood-crate.
    private const string WoodCrateFbx = "Assets/TeamBuilding/Art/WoodCrate/WoodCrate.fbx";
    // Turn the model if its boards face the wrong way after import.
    private const float WoodCrateYaw = 0f;

    /// <summary>
    /// Place the imported crate model if it is in the project, scaled so its footprint matches the 1.2 x 1.3 m
    /// placeholder and standing on the ground. Returns null (placeholder look) when the FBX isn't there.
    /// </summary>
    private static GameObject WoodCrateModel(Transform crate, out Transform lid, out float sideX)
    {
        lid = null;
        sideX = .63f;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WoodCrateFbx);
        if (!prefab) return null;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "Wood crate (model)";
        model.transform.SetParent(crate, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0, WoodCrateYaw, 0);
        foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        var b = LocalBounds(crate, model);
        if (b.size.x > .01f && b.size.z > .01f)
        {
            float sx = 1.2f / b.size.x, sz = 1.3f / b.size.z;
            model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(sx, Mathf.Min(sx, sz), sz));
            b = LocalBounds(crate, model);
        }
        model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        // The paper sits on the inset planks (x = 0.565 m in the FBX), inside the projecting lid and rails.
        sideX = model.transform.localPosition.x + .565f * model.transform.localScale.x;
        foreach (var t in model.GetComponentsInChildren<Transform>())
            if (t != model.transform && t.name.ToLowerInvariant().Contains("lid")) { lid = t; break; }
        return model;
    }

    // The Blender vending machine (Dec 23): files from E:\USC\00_SideProject\models\vending-machine.
    private const string VendingFbx = "Assets/TeamBuilding/Art/VendingMachine/VendingMachine.fbx";
    // Turn the model if its front doesn't face the alcove opening (+x) after import.
    private const float VendingYaw = 90f; // the FBX front faces +z

    /// <summary>
    /// Replace a grey placeholder box's look with an imported model, if the FBX is in the project: the model is
    /// fitted to the box's size (uniform scale, standing on the box's floor, centred on it) and the box keeps its
    /// collider and occluder role but stops drawing. Returns null and leaves the placeholder when there's no FBX.
    /// </summary>
    private static GameObject SwapInModel(GameObject placeholder, string fbxPath, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (!prefab) return null;
        // An empty holder with the placeholder's position/rotation but no scale, so the model isn't stretched.
        var holder = new GameObject(placeholder.name + " (model)").transform;
        holder.SetParent(placeholder.transform.parent, false);
        holder.position = placeholder.transform.position;
        holder.rotation = placeholder.transform.rotation;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(holder, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        var size = placeholder.transform.lossyScale;
        var b = LocalBounds(holder, model);
        if (b.size.x > .01f && b.size.y > .01f && b.size.z > .01f)
        {
            float k = Mathf.Min(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
            model.transform.localScale *= k;
            b = LocalBounds(holder, model);
        }
        model.transform.localPosition -= new Vector3(b.center.x, b.min.y + size.y * .5f, b.center.z);
        placeholder.GetComponent<Renderer>().enabled = false;
        return model;
    }

    // The Blender cement mixer (Dec 23): files from E:\USC\00_SideProject\models\cement-mixer.
    private const string MixerFbx = "Assets/TeamBuilding/Art/CementMixer/CementMixer.fbx";
    // Turn the model if it faces the wrong way after import (drum mouth should face the pit, -x).
    private const float MixerYaw = -90f; // drum mouth faces +z in the FBX

    /// <summary>
    /// Swap the grey mixer (frame, drum, wheels) for the Blender model if it's imported. Kept at its own size
    /// (it is modelled in metres, about 1.5 x 1.05 x 1.4 m), standing on the ground centred where the placeholder was,
    /// with one box collider around it so the NavMesh and the player go round it.
    /// </summary>
    private static void MixerModel(Transform mixer, Vector3 centre) => GroupModel(mixer, centre, MixerFbx, MixerYaw, "Cement mixer (model)");

    // The Blender concrete bags (Dec 23): files from E:\USC\00_SideProject\models\concrete-bags.
    // Pallet, neat stack and three loose bags (one torn), about 1.27 x 1.15 x 0.69 m.
    private const string BagsFbx = "Assets/TeamBuilding/Art/ConcreteBags/ConcreteBags.fbx";
    // Turn the model if the torn bag should face another way after import.
    private const float BagsYaw = 0f;

    /// <summary>
    /// Swap a grey placeholder group (several boxes) for one Blender model at real size, standing on the ground at
    /// <paramref name="centre"/>, with one box collider that the NavMesh treats as not walkable.
    /// </summary>
    private static Transform GroupModel(Transform group, Vector3 centre, string fbx, float yaw, string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (!group || !prefab) return null;
        foreach (var r in group.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var c in group.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var holder = new GameObject(name).transform;
        holder.SetParent(group, false);
        holder.position = centre;
        holder.rotation = Quaternion.identity;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(holder, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var b = LocalBounds(holder, model);
        model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        var col = holder.gameObject.AddComponent<BoxCollider>();
        col.center = Vector3.up * b.size.y * .5f;
        col.size = b.size;
        var modifier = holder.gameObject.AddComponent<NavMeshModifier>();
        modifier.overrideArea = true;
        modifier.area = NavMesh.GetAreaFromName("Not Walkable");
        return holder;
    }

    // The Blender wood planks and dirt piles (Dec 23): E:\USC\00_SideProject\models\wood-planks and \dirt-piles.
    private const string PlanksFbx = "Assets/TeamBuilding/Art/WoodPlanks/WoodPlanks.fbx";
    private const string DirtFbx = "Assets/TeamBuilding/Art/DirtPiles/DirtPiles.fbx";
    // Turn these if a piece comes in sideways (walkway should run along x, across the pit).
    private const float WalkwayYaw = 0f;
    private const float DirtYaw = 15f;

    /// <summary>
    /// The walkway across the pit (placeholder plank or the Blender one) that Mae drags aside before the drop,
    /// plus the Blender dirt piles and spare boards when they're imported.
    /// </summary>
    private static void PitPropModels(Transform pit, Vector3 c)
    {
        if (!pit) return;
        // Where Mae drags the walkway: flat on the ground south of the pit, beyond the cones.
        var aside = c + new Vector3(-.7f, .01f, -2.2f);
        var plank = pit.Find("Plank across the pit");
        GameObject walkway = plank ? plank.gameObject : null;
        var modelWalkway = PlaceChild(PlanksFbx, "WoodPlanks_Walkway", pit, c + new Vector3(0, .03f, .3f), WalkwayYaw, false);
        if (modelWalkway)
        {
            if (plank) Object.DestroyImmediate(plank.gameObject);
            walkway = modelWalkway;
            aside.y = 0;
        }
        if (walkway)
        {
            var w = walkway.AddComponent<MotelPitWalkway>();
            w.asidePosition = aside;
            w.asideEuler = new Vector3(0, WalkwayYaw, 0);
        }
        PlaceChild(PlanksFbx, "WoodPlanks_Stack", pit, c + new Vector3(-4.25f, 0, -2.58f), 80f, true);
        // Keep the north-north-east side clear: the crate comes in from there.
        PlaceChild(PlanksFbx, "WoodPlanks_Snapped", pit, c + new Vector3(-2.88f, 0, -2.97f), 35f, false);

        var dirt = pit.Find("Dirt pile");
        if (PlaceChild(DirtFbx, "DirtPiles_Large", pit, c + new Vector3(-2.75f, 0, .5f), DirtYaw, true) && dirt)
            Object.DestroyImmediate(dirt.gameObject);
        PlaceChild(DirtFbx, "DirtPiles_Small", pit, c + new Vector3(-3.2f, 0, 2.3f), -20f, true);
        MaePitSet(pit, c);
    }

    // Mae's pit set (Dec 23, Emily: "put them in unity like first picture", mae_pit_all_props.png).
    // Files from E:\USC\00_SideProject\models\<prop>. Positions are pit-relative (x east, z north), matching the
    // picture: dirt + shovel north-west, wheelbarrow west, barrier south-west, toolbox + thermos south, bucket
    // south-east, bags + mixer east, work light north-east, hose north. North-north-east stays clear for the crate.
    private const string ArtFolder = "Assets/TeamBuilding/Art/";
    private const float PitYaw = 180f;      // Pit_Pipe should end up on the south wall
    private static readonly Vector3 LadderAsideEuler = new(104f, 180f, 0f); // lying flat beside the pit after Mae pulls it out

    private static void MaePitSet(Transform pit, Vector3 c)
    {
        // The pit itself: hole lining, burst pipe on the south wall, puddle. The grey floor and the pipe through the
        // middle (which the crate landed on) stop drawing.
        if (PlaceChild(ArtFolder + "Pit/Pit.fbx", null, pit, c, PitYaw, false, centre: false)) // pivot is the hole's centre
        {
            foreach (var name in new[] { "Pit floor", "Water pipe" })
                if (pit.Find(name)) pit.Find(name).GetComponent<Renderer>().enabled = false;
            // Back the crack between the southeast slabs where it extends inside the asphalt cutout.
            Box("Rim backing", pit, c + new Vector3(.98f, -.08f, -.98f), new Vector3(.14f, .08f, .14f), "PitFloor", collider: false);
        }

        var shovel = pit.Find("Shovel");
        if (PlaceChild(ArtFolder + "Shovel/Shovel.fbx", null, pit, c + new Vector3(-2.4f, .04f, .3f), 200f, false) && shovel)
            Object.DestroyImmediate(shovel.gameObject);
        PlaceChild(ArtFolder + "Wheelbarrow/Wheelbarrow.fbx", null, pit, c + new Vector3(-3.12f, 0, -1.18f), 180f, true);
        PlaceChild(ArtFolder + "Barrier/Barrier.fbx", null, pit, c + new Vector3(-1.25f, 0, -3f), 180f, true);
        PlaceChild(ArtFolder + "Toolbox/Toolbox.fbx", null, pit, c + new Vector3(.05f, 0, -3.68f), 180f, true);
        PlaceChild(ArtFolder + "Bucket/Bucket.fbx", null, pit, c + new Vector3(1.37f, 0, -1.49f), 180f, true);
        PlaceChild(ArtFolder + "GardenHose/GardenHose.fbx", null, pit, c + new Vector3(-.95f, 0, 2.78f), 180f, false);
        // Lamp faces -Y in Blender: turn it to look at the pit from the north-east.
        var light = PlaceChild(ArtFolder + "WorkLight/WorkLight.fbx", null, pit, c + new Vector3(2.57f, 0, 1.92f), 230f, true);
        if (light)
        {
            var lens = light.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "WorkLight_Lens");
            var glow = AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "WorkLight/WorkLight_Lens.mat");
            if (lens && glow) lens.sharedMaterial = glow;
            var spot = new GameObject("Work light beam").AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.transform.SetParent(light.transform, false);
            spot.transform.position = lens ? lens.bounds.center + light.transform.forward * .09f : light.transform.position + Vector3.up * 1.65f;
            spot.transform.LookAt(c + Vector3.down * .5f);
            spot.range = 8f;
            spot.spotAngle = 70f;
            spot.intensity = 16f;
            spot.color = new Color(1f, .9f, .72f);
            spot.shadows = LightShadows.Soft;
        }
        // Ladder down the north wall; Mae pulls it out with the walkway before the crate drops.
        var ladder = PlaceChild(ArtFolder + "Ladder/Ladder.fbx", null, pit, c + new Vector3(-.4f, -.95f, .51f), 180f, false, centre: false);
        if (ladder)
        {
            var w = ladder.AddComponent<MotelPitWalkway>();
            w.asidePosition = c + new Vector3(1.94f, .043f, 1.13f);
            w.asideEuler = LadderAsideEuler;
        }
    }

    /// <summary>
    /// Place one named top-level piece of an imported FBX on the ground at <paramref name="at"/> (pivots are on the
    /// floor). With <paramref name="solid"/> it gets a box collider the NavMesh treats as not walkable.
    /// Returns null when the FBX or the piece isn't there.
    /// </summary>
    private static GameObject PlaceChild(string fbx, string piece, Transform parent, Vector3 at, float yaw, bool solid, bool centre = true)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (!prefab || (piece != null && !prefab.transform.Find(piece))) return null;
        var holder = new GameObject((piece ?? prefab.name).Replace('_', ' ')).transform;
        holder.SetParent(parent, false);
        holder.position = new Vector3(at.x, at.y, at.z);
        holder.rotation = Quaternion.Euler(0, yaw, 0);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(holder, false);
        if (piece != null)
            foreach (Transform child in model.transform.Cast<Transform>().ToList())
                if (child.name != piece) Object.DestroyImmediate(child.gameObject);
        foreach (var col in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
        var b = LocalBounds(holder, model);
        if (centre) model.transform.localPosition -= new Vector3(b.center.x, 0, b.center.z); // keep the floor pivot's height
        if (solid)
        {
            var box = holder.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, Mathf.Max(b.max.y, .05f) * .5f, 0);
            box.size = new Vector3(b.size.x, Mathf.Max(b.max.y, .05f), b.size.z);
            var modifier = holder.gameObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = NavMesh.GetAreaFromName("Not Walkable");
        }
        return holder.gameObject;
    }

    // The Blender traffic cones (Dec 23): files from E:\USC\00_SideProject\models\traffic-cones.
    // One FBX with three separate cones (upright, dented, knocked over), 0.7 m tall upright.
    private const string ConesFbx = "Assets/TeamBuilding/Art/TrafficCones/TrafficCones.fbx";

    /// <summary>
    /// Swap each grey pit cone for one of the Blender cones (in name order), standing where the placeholder stood,
    /// with a box collider around the model in place of the placeholder's cylinder.
    /// </summary>
    private static void ConeModels(Transform pit)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ConesFbx);
        if (!pit || !prefab) return;
        var kinds = new List<string>();
        foreach (Transform child in prefab.transform)
            if (child.GetComponentInChildren<Renderer>()) kinds.Add(child.name);
        kinds.Sort();
        if (kinds.Count == 0) return;
        var placeholders = new List<Transform>();
        foreach (Transform t in pit) if (t.name == "Cone") placeholders.Add(t);
        for (int i = 0; i < placeholders.Count; i++)
        {
            var ph = placeholders[i];
            var basePos = new Vector3(ph.position.x, 0, ph.position.z);
            if (i == 0) basePos += new Vector3(-.19f, 0, -.51f); // Clear the wheelbarrow.
            if (i == 1) basePos.z -= 2.32f; // Keep Mae's path between the bucket and toolbox open.
            if (i == 2) basePos.z += .2f; // Keep the fallen cone clear of the dirt pile.
            ph.GetComponent<Renderer>().enabled = false;
            Object.DestroyImmediate(ph.GetComponent<Collider>());
            var holder = new GameObject($"Cone (model {i + 1})").transform;
            holder.SetParent(pit, false);
            holder.position = basePos;
            holder.rotation = Quaternion.Euler(0, i * 73f, 0);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.transform.SetParent(holder, false);
            string keep = kinds[i % kinds.Count];
            foreach (Transform child in model.transform.Cast<Transform>().ToList())
                if (child.name != keep) Object.DestroyImmediate(child.gameObject);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var b = LocalBounds(holder, model);
            model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            var col = holder.gameObject.AddComponent<BoxCollider>();
            col.center = Vector3.up * b.size.y * .5f;
            col.size = b.size;
            // The default 0.75 m step height otherwise lets Mae walk over these cones.
            var modifier = holder.gameObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = NavMesh.GetAreaFromName("Not Walkable");
        }
    }

    /// <summary>
    /// Modular kit pieces (Dec 23, Emily: walls, ground, sidewalks and roads should be modular). Fills a grey
    /// placeholder box with repeats of one module along its longest side: each module is placed at its own size,
    /// spaced <paramref name="module"/> metres apart, stretched along that side only so the run ends flush, and the
    /// placeholder keeps its collider (so doors, clues, the NavMesh and the crate route don't move) but stops drawing.
    /// Returns the number of modules placed (0 = FBX or piece missing, placeholder left as it is).
    /// </summary>
    private static int TileModules(GameObject placeholder, string fbx, string piece, float module, float yaw = 0f)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (!placeholder || !prefab || (piece != null && !prefab.transform.Find(piece)) || module <= .01f) return 0;
        var size = placeholder.transform.lossyScale;
        bool alongX = size.x >= size.z;
        float run = alongX ? size.x : size.z;
        int count = Mathf.Max(1, Mathf.RoundToInt(run / module));
        float step = run / count;
        var axis = placeholder.transform.rotation * (alongX ? Vector3.right : Vector3.forward);
        var floor = placeholder.transform.position - Vector3.up * size.y * .5f;
        var holder = new GameObject(placeholder.name + " (modules)").transform;
        holder.SetParent(placeholder.transform.parent, true);
        for (int i = 0; i < count; i++)
        {
            var at = floor + axis * (-run * .5f + step * (i + .5f));
            var m = PlaceChild(fbx, piece, holder, at, placeholder.transform.eulerAngles.y + yaw + (alongX ? 0 : 90), false);
            if (!m) continue;
            m.transform.localScale = new Vector3(step / module, 1, 1);
        }
        placeholder.GetComponent<Renderer>().enabled = false;
        return count;
    }

    private static Transform FindNamed(Transform parent, string part)
    {
        if (!parent) return null;
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t != parent && t.name.ToLowerInvariant().Contains(part)) return t;
        return null;
    }

    private static Bounds LocalBounds(Transform space, GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = new Bounds(Vector3.zero, Vector3.zero);
        bool first = true;
        foreach (var r in rs)
        {
            // World-aligned bounds would inflate the footprint when the crate faces the pit.
            var local = r.localBounds;
            var toCrate = space.worldToLocalMatrix * r.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = toCrate.MultiplyPoint3x4(corner);
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    private static void PlaceholderNails(Transform crate)
    {
        var nails = new GameObject("Nails (hurried, mismatched)").transform;
        nails.SetParent(crate, false);
        // (local x, local z, tilt degrees, rusty?) along the lid's edges: uneven spacing, some bent over.
        // Dec 23 (Emily): fewer, subtler. Mostly flush; just one sticks up bent and one is rusty.
        var spots = new (float x, float z, float tilt, bool rust)[]
        {
            (-.56f, -.5f, 3, false), (-.57f, .35f, 0, false), (.56f, -.2f, 34, false), (.55f, .55f, 5, true), (.2f, -.62f, 0, false),
        };
        int n = 0;
        foreach (var (x, z, tilt, rust) in spots)
        {
            var nail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            nail.name = tilt > 25 ? $"Nail {++n} (bent)" : $"Nail {++n}";
            Object.DestroyImmediate(nail.GetComponent<Collider>());
            nail.transform.SetParent(nails, false);
            nail.transform.localPosition = new Vector3(x, tilt > 25 ? .985f : .965f, z);
            nail.transform.localRotation = Quaternion.Euler(tilt, (n * 47) % 360, 0);
            nail.transform.localScale = new Vector3(.018f, tilt > 25 ? .035f : .012f, .018f);
            nail.GetComponent<Renderer>().sharedMaterial = Mats[rust ? "Rust" : "Metal"];
            var head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            head.name = "Head";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(nail.transform, false);
            head.transform.localPosition = Vector3.up * 1f;
            head.transform.localScale = new Vector3(1.8f, tilt > 25 ? .15f : .4f, 1.8f);
            head.GetComponent<Renderer>().sharedMaterial = Mats[rust ? "Rust" : "Metal"];
        }

    }

    private static void CrateLabelAndFlies(Transform crate, float sideX)
    {
        // Label on the side the traveller first sees (local +x), slightly crooked.
        var label = GameObject.CreatePrimitive(PrimitiveType.Cube);
        label.name = "Label: MAE - TOWER PARTS";
        Object.DestroyImmediate(label.GetComponent<Collider>());
        label.transform.SetParent(crate, false);
        label.transform.localPosition = new Vector3(sideX + .005f, .55f, .1f);
        label.transform.localRotation = Quaternion.Euler(3, 0, 0);
        label.transform.localScale = new Vector3(.01f, .26f, .62f);
        label.GetComponent<Renderer>().sharedMaterial = Mats["Label"];
        var text = new GameObject("Handwriting").AddComponent<TextMesh>();
        text.transform.SetParent(crate, false);
        text.transform.localPosition = new Vector3(sideX + .013f, .55f, .1f);
        text.transform.localRotation = Quaternion.Euler(0, -90, -3);
        text.text = "MAE -\nTOWER PARTS";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontStyle = FontStyle.Italic;
        text.fontSize = 48;
        text.characterSize = .011f;
        // Black alpha darkens the lit paper instead of glowing; depth testing keeps the ink behind the player and crate.
        text.color = new Color(0f, 0f, 0f, .9f);
        const string inkPath = MaterialFolder + "/MB_LabelInk.mat";
        var ink = AssetDatabase.LoadAssetAtPath<Material>(inkPath);
        if (!ink) { ink = new Material(Shader.Find("Sprites/Default")) { name = "Label ink" }; AssetDatabase.CreateAsset(ink, inkPath); }
        ink.mainTexture = text.font.material.mainTexture;
        text.GetComponent<Renderer>().sharedMaterial = ink;

        var flies = new GameObject("Flies").AddComponent<MotelCrateFlies>();
        flies.transform.SetParent(crate, false);
        flies.material = Mats["Fly"];
        flies.count = 2;
    }

    private static Transform PitFill(Transform parent, Vector3 pitCentre, out Vector3 from, out Vector3 to)
    {
        var fill = Box("Wet concrete (pour)", parent, pitCentre, new Vector3(PitHalf * 2 - .02f, 1f, PitHalf * 2 - .02f), "Concrete", collider: false);
        from = pitCentre + Vector3.up * (-PitDepth - .52f);
        to = pitCentre + Vector3.up * -.53f;
        fill.transform.localPosition = from;
        fill.SetActive(false);
        return fill.transform;
    }

    private static void Clues(Transform parent, Transform crate, Vector3 pitCentre)
    {
        var c = Group("Clues", parent);
        Box("Camera recorder", c, new Vector3(-11f, 1.1f, -7.9f), new Vector3(.45f, .18f, .35f), "Metal", collider: false)
            .AddComponent<MotelInspectable>().Set("office_camera", "Camera recorder");
        Box("Receipt book", c, new Vector3(-7.9f, 1.13f, -6.3f), new Vector3(.3f, .05f, .22f), "Trim", collider: false)
            .AddComponent<MotelInspectable>().Set("receipt_book", "Receipt book");
        Marker("Sedan (driver door)", c, new Vector3(4.9f, 1f, -3.6f)).AddComponent<MotelInspectable>().Set("sedan", "Dusty sedan");
        Marker("Room 4 door (clue)", c, new Vector3(6.6f, 1f, 7.85f)).AddComponent<MotelInspectable>().Set("room4_door", "Room 4 door");
        Marker("Crate nails (clue)", crate, crate.position + Vector3.up * 1f).AddComponent<MotelInspectable>().Set("crate_nails", "Crate nails");
        Marker("Crate label (clue)", crate, crate.TransformPoint(new Vector3(.7f, .55f, .1f))).AddComponent<MotelInspectable>().Set("crate_label", "Crate label");
        Box("Guest log", c, new Vector3(-9.3f, 1.13f, -6.15f), new Vector3(.36f, .05f, .26f), "Desk", collider: false)
            .AddComponent<MotelInspectable>().Set("guest_log", "Guest log");
        Marker("Otto's pickup (driver door)", c, new Vector3(7.9f, 1f, 3.2f)).AddComponent<MotelInspectable>().Set("otto_pickup", "Otto's pickup");
        Marker("Room 3 door (yours)", c, Room3Door).AddComponent<MotelInspectable>().Set("room3_door", "Room 3 (yours)");

        // Loose nails by room 4, the same mismatched mix as on the crate.
        var loose = Group("Loose nails by room 4", c);
        for (int i = 0; i < 6; i++)
        {
            var nail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            nail.name = "Loose nail";
            Object.DestroyImmediate(nail.GetComponent<Collider>());
            nail.transform.SetParent(loose, false);
            nail.transform.position = new Vector3(5.7f + i * .23f, .135f, 7.15f + (i % 3) * .12f);
            nail.transform.rotation = Quaternion.Euler(90, i * 61, 0);
            nail.transform.localScale = new Vector3(.03f, .055f, .03f);
            nail.GetComponent<Renderer>().sharedMaterial = Mats[i % 2 == 0 ? "Rust" : "Metal"];
        }
        Marker("Loose nails (clue)", c, new Vector3(6.3f, .4f, 7.25f)).AddComponent<MotelInspectable>().Set("room4_nails", "Loose nails");
        // The Blender mixer has Mae's card on its motor box: that piece becomes the clue.
        var modelCard = FindNamed(root.Find("Pipe pit/Cement mixer/Cement mixer (model)"), "card");
        var card = modelCard ? modelCard.gameObject
            : Box("Mae's business card", c, pitCentre + MixerOffset + new Vector3(2.6f, .62f, .75f), new Vector3(.12f, .02f, .08f), "Card", collider: false);
        var inspect = card.AddComponent<MotelInspectable>();
        inspect.Set("mae_card", "Business card");
        inspect.hideWhenFound = true;
    }

    private static GameObject Marker(string name, Transform parent, Vector3 at)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        return go;
    }

    private static void Set(this MotelInspectable i, string clueId, string prompt)
    {
        i.clueId = clueId;
        i.prompt = prompt;
    }

    // ---------------------------------------------------------------- NPCs

    private static List<MotelNpc> Npcs(Transform parent, Vector3 pit)
    {
        var group = Group("NPCs", parent);
        var stops = Group("Routine stops", group);
        var list = new List<MotelNpc>
        {
            Npc(group, stops, MotelCast.Juno, "Juno", new Vector3(-8.6f, 0, -5.05f), new[]
            {
                // After the check-in intro she searches for Otto's key ring, then loops back to the desk.
                (new Vector3(-10.0f, 0, -7.6f), 270f),   // back counter
                (new Vector3(6.0f, 0, 7.0f), 0f),        // room 4 (Otto's last stop)
                (new Vector3(10.2f, 0, 7.6f), 0f),       // tool shed
                (new Vector3(9f, 0, .1f), 0f),           // Otto's pickup
                (new Vector3(-8.6f, 0, -5.05f), 180f),   // back behind the front desk
            }),
            // Rook starts at the front desk, ahead of the traveller in the check-in line.
            Npc(group, stops, MotelCast.Rook, "Rook", new Vector3(-8.6f, 0, -7.15f), new[]
            {
                (new Vector3(6.6f, 0, 7.0f), 180f),      // outside room 4
                (new Vector3(4.6f, 0, 4.6f), 135f),      // keeping an eye on the crate
                (new Vector3(-9.9f, 0, 3.7f), 270f),     // vending machine
                (new Vector3(-2.0f, 0, 6.2f), 120f),     // walkway, watching the pit
            }),
            Npc(group, stops, MotelCast.Mae, "Mae", pit + MixerOffset + new Vector3(3.5f, 0, 1.9f), new[]
            {
                (pit + MixerOffset + new Vector3(3.5f, 0, 1.9f), 240f), // at the mixer
                (pit + new Vector3(2.4f, 0, -2.4f), 0f),  // concrete bags
                (pit + new Vector3(-.2f, 0, -1.9f), 0f),  // looking into the pit
                (pit + MixerOffset + new Vector3(3.6f, 0, -.2f), 270f),
            }),
            Npc(group, stops, MotelCast.Bram, "Bram", CrateStart + new Vector3(.3f, 0, 1.0f), new[]
            {
                (CrateStart + new Vector3(.3f, 0, 1.0f), 197f), // behind the crate, by room 3
                (new Vector3(10.2f, 0, 7.6f), 0f),              // tool shed door
                (new Vector3(9f, 0, .1f), 0f),                  // pickup tailgate
            }),
        };
        return list;
    }

    private static MotelNpc Npc(Transform parent, Transform stops, string id, string name, Vector3 at, (Vector3 p, float yaw)[] routine)
    {
        var go = new GameObject($"{name} (NPC)");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(go.transform, false);
        body.transform.localPosition = Vector3.up * .9f;
        body.transform.localScale = new Vector3(.7f, .9f, .7f);
        body.GetComponent<Renderer>().sharedMaterial = Mats[name];

        var col = go.AddComponent<CapsuleCollider>();
        col.center = Vector3.up * .9f;
        col.height = 1.8f;
        col.radius = .35f;

        var agent = go.AddComponent<NavMeshAgent>();
        agent.radius = .35f;
        if (id == MotelCast.Juno) agent.avoidancePriority = 45; // Break ties with Mae beside the mixer.
        agent.height = 1.8f;
        agent.angularSpeed = 360f;
        agent.acceleration = 12f;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

        var npc = go.AddComponent<MotelNpc>();
        npc.npcId = id;
        int n = 0;
        foreach (var (p, yaw) in routine)
        {
            var stop = new GameObject($"{name} stop {++n}").transform;
            stop.SetParent(stops, false);
            stop.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            npc.routine.Add(stop);
        }
        return npc;
    }

    // ---------------------------------------------------------------- player

    private static MotelPlayer SandboxPlayer()
    {
        var player = new GameObject("Player (traveller)");
        // In line behind Rook at the front desk; nobody behind you.
        player.transform.SetPositionAndRotation(new Vector3(-7.3f, .05f, -7.6f), Quaternion.Euler(0, 290, 0));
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
        cam.nearClipPlane = .05f;
        cam.farClipPlane = 200;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.gameObject.AddComponent<AudioListener>();

        var motel = player.AddComponent<MotelPlayer>();
        motel.view = cam;
        motel.areaLabels = root.Find("Area labels (blockout)");
        cam.fieldOfView = motel.fieldOfView;
        cam.transform.position = player.transform.TransformPoint(motel.shoulderOffset);
        cam.transform.LookAt(player.transform.TransformPoint(motel.lookAtOffset));
        return motel;
    }
}
