using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The rest of the motel from Blender (Dec 23, Emily: "start with group 1 and put them in unity, then group 2,
/// group 3"). Files are on Emily's laptop under E:\USC\00_SideProject\models\ and copied into
/// Assets/TeamBuilding/Art/&lt;Name&gt;/; with an FBX missing, its grey placeholder stays. Kit pieces are real size in
/// metres with their front on +Z at yaw 0, pivots as noted, and pieces in one FBX spread apart, so each piece is placed
/// by name with its local position reset. Grey placeholders keep their colliders (cover, overhearing, NavMesh) but stop
/// drawing.
/// </summary>
public static partial class MotelBlockoutBuilder
{
    private const string KitArt = "Assets/TeamBuilding/Art/";

    /// <summary>
    /// Place pieces of an FBX at <paramref name="at"/> / <paramref name="yaw"/> with their pivots on that point.
    /// The first piece anchors the assembly. Local rotations reset unless listed in <paramref name="keepRotation"/>.
    /// Returns null when the FBX or none of the pieces is there.
    /// </summary>
    private static GameObject PlacePieces(string fbx, Transform parent, Vector3 at, float yaw, string name,
        string[] pieces, params string[] keepRotation)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (!prefab || !pieces.Any(p => prefab.transform.Find(p))) return null;
        var holder = new GameObject(name).transform;
        holder.SetParent(parent, false);
        holder.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(holder, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        var anchor = prefab.transform.Find(pieces.First(p => prefab.transform.Find(p))).localPosition;
        foreach (Transform child in model.transform.Cast<Transform>().ToList())
        {
            if (!pieces.Contains(child.name)) { Object.DestroyImmediate(child.gameObject); continue; }
            // Leaves and the pickup tailgate pivot at their hinges. Preserve offsets within each assembly.
            child.localPosition -= anchor;
            if (!keepRotation.Contains(child.name)) child.localRotation = Quaternion.identity;
        }
        foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return holder.gameObject;
    }

    /// <summary>All top-level pieces of an FBX whose names start with <paramref name="prefix"/>.</summary>
    private static string[] PiecesOf(string fbx, string prefix)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        return prefab ? prefab.transform.Cast<Transform>().Select(t => t.name).Where(n => n.StartsWith(prefix)).ToArray() : new string[0];
    }

    private static void HideRenderers(Transform t)
    {
        if (!t) return;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
    }

    // ------------------------------------------------------------------ group 1: doors and cars (environment)

    private static readonly float[] DoorwayX = { -5.4f, -1.4f, 2.6f, 6.6f };

    /// <summary>Room doors, room numbers and both cars. Runs before the NavMesh bake.</summary>
    private static void KitDoorsAndCars()
    {
        var rooms = root.Find("Rooms 1-4");
        const string doors = KitArt + "MotelDoors/MotelDoors.fbx";
        // With the room-block layout in, its file places the doors and numbers instead.
        if (rooms && AssetDatabase.LoadAssetAtPath<GameObject>(doors) && !File.Exists(RoomsLayout))
        {
            for (int n = 1; n <= 4; n++)
            {
                var at = new Vector3(DoorwayX[n - 1], .12f, 8f);
                bool broken = n == 4;
                var placed = broken
                    ? PlacePieces(doors, rooms, at, 180f, "Door 4 (model, damaged)",
                        new[] { "BrokenDoor_Frame", "BrokenDoor_Leaf", "BrokenDoor_Splinters" }, "BrokenDoor_Leaf")
                    : PlacePieces(doors, rooms, at, 180f, $"Door {n} (model)", new[] { "Door_Frame", "Door_Leaf" });
                if (!placed) continue;
                HideRenderers(rooms.Find(broken ? "Door 4 (damaged)" : $"Door {n}"));
                if (broken) HideRenderers(rooms.Find("Splintered frame"));
                if (PlacePieces(doors, rooms, new Vector3(DoorwayX[n - 1], 2.52f, 8f), 180f, $"Room number {n} (model)", new[] { $"RoomNumber_{n}" }))
                    HideRenderers(rooms.Find($"Room number {n}"));
            }
        }

        var parking = root.Find("Parking");
        if (!parking) return;
        foreach (var (grey, fbx, prefix, at) in new[]
                 {
                     ("Sedan (dusty, cash guest)", KitArt + "Sedan/Sedan.fbx", "Sedan_", new Vector3(6f, 0, -4.5f)),
                     ("Pickup", KitArt + "Pickup/Pickup.fbx", "Pickup_", new Vector3(9f, 0, 3f)),
                 })
        {
            var pieces = PiecesOf(fbx, prefix);
            if (pieces.Length == 0) continue;
            if (PlacePieces(fbx, parking, at, 0f, grey + " (model)", pieces))
                HideRenderers(parking.Find(grey)); // colliders stay: cover and overhearing
        }
    }

    // ------------------------------------------------------------------ groups 2-4: layout files

    // Placement files from the modelling thread (motel-assembly\layout_*.json, copied here). Each entry:
    // piece (object name in the FBX), fbx (path; its file name picks Art/<Name>/<Name>.fbx), group, position
    // (Unity world x,y,z), yaw (Unity Y degrees), and an optional note = keep the imported local rotation.
    private const string AssemblyFolder = KitArt + "MotelAssembly/";
    private const string OfficeLayout = AssemblyFolder + "layout_office.json";
    private const string RoomsLayout = AssemblyFolder + "layout_rooms.json";
    private const string YardLayout = AssemblyFolder + "layout_yard.json";
    // Placed by KitClues instead, so they keep their inspect prompts.
    private static readonly HashSet<string> PlacedElsewhere = new() { "GuestLog", "ReceiptBook", "CameraRecorder" };

    /// <summary>
    /// Assemble the office, the room block and shed, and the yard from their layout files, then hide the grey
    /// blockout they replace (renderers only: colliders, doorways, the NavMesh and the crate route stay).
    /// Runs before the NavMesh bake.
    /// </summary>
    private static void KitLayouts()
    {
        if (AssembleLayout(OfficeLayout) > 0)
            HideGrey(root.Find("Office"));
        if (AssembleLayout(RoomsLayout) > 0)
        {
            HideGrey(root.Find("Rooms 1-4"));
            HideGrey(root.Find("Ice and vending alcove"));
            HideGrey(root.Find("Tool shed"));
        }
        if (AssembleLayout(YardLayout) > 0)
        {
            ApplyGroundPaint(root.Find("Motel kit"));
            HideGrey(root.Find("Ground"));
            HideGrey(root.Find("Bounds"));
            HideGrey(root.Find("Lights"));
            foreach (Transform t in root.Find("Parking") ? root.Find("Parking") : root)
                if (t.name == "Stall line") HideRenderers(t);
        }
    }

    /// <summary>
    /// Put the ground, sidewalk and road kit pieces on the paintable ground material (shader "TeamBuilding/Ground
    /// Paint", same textures as MotelGround.mat) with Emily's painted mask. The material and mask are created once
    /// and never overwritten, so painting and tweaks survive rebuilds.
    /// </summary>
    private static void ApplyGroundPaint(Transform kit)
    {
        var shader = Shader.Find("TeamBuilding/Ground Paint");
        if (!kit || !shader) return;
        var paint = AssetDatabase.LoadAssetAtPath<Material>(MotelGroundPaint.MaterialPath);
        foreach (var r in kit.GetComponentsInChildren<Renderer>(true))
        {
            var src = r.sharedMaterial;
            if (!src || !src.name.StartsWith("MotelGround")) continue;
            if (!paint)
            {
                Directory.CreateDirectory(MotelGroundPaint.Folder);
                paint = new Material(shader) { name = "MotelGround_Paint" };
                foreach (var tex in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    if (src.HasProperty(tex) && src.GetTexture(tex)) paint.SetTexture(tex, src.GetTexture(tex));
                if (src.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                if (src.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", src.GetFloat("_Smoothness"));
                paint.SetTexture("_PaintMask", MotelGroundPaint.EnsureMask());
                paint.SetVector("_MaskRect", MotelGroundPaint.MaskRect);
                AssetDatabase.CreateAsset(paint, MotelGroundPaint.MaterialPath);
            }
            if (src != paint) r.sharedMaterial = paint;
        }
        // Puddle water from the modelling thread (copied into Art/GroundPaint on the laptop). Only fills empty slots.
        if (paint)
        {
            var waterTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MotelGroundPaint.Folder + "/PuddleWater_BaseColor.png");
            var waterNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(MotelGroundPaint.Folder + "/PuddleWater_Normal.png");
            if (waterTex && !paint.GetTexture("_WaterMap")) { paint.SetTexture("_WaterMap", waterTex); paint.SetColor("_WaterColor", Color.white); }
            if (waterNrm && paint.HasProperty("_WaterBumpMap") && !paint.GetTexture("_WaterBumpMap")) paint.SetTexture("_WaterBumpMap", waterNrm);
            EditorUtility.SetDirty(paint);
        }
    }

    /// <summary>Place every entry of one layout file. Returns how many pieces went in (0 = no file).</summary>
    private static int AssembleLayout(string path)
    {
        if (!File.Exists(path)) return 0;
        var json = JToken.Parse(File.ReadAllText(path));
        var entries = json is JArray a ? a : (JArray)(json["pieces"] ?? json["entries"] ?? json.Children<JProperty>().First(p => p.Value is JArray).Value);
        var kit = root.Find("Motel kit") ?? Group("Motel kit");
        var prefabs = new Dictionary<string, GameObject>();
        int placed = 0;
        foreach (var e in entries)
        {
            string piece = (string)e["piece"];
            if (string.IsNullOrEmpty(piece) || PlacedElsewhere.Contains(piece)) continue;
            string file = Path.GetFileName(((string)e["fbx"] ?? "").Replace('\\', '/'));
            string fbx = KitArt + Path.GetFileNameWithoutExtension(file) + "/" + file;
            if (!prefabs.TryGetValue(fbx, out var prefab)) prefabs[fbx] = prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var source = prefab ? prefab.transform.Find(piece) : null;
            if (!source) { Debug.LogWarning($"Motel kit: {piece} not found in {fbx}"); continue; }

            string groupName = (string)e["group"] ?? Path.GetFileNameWithoutExtension(file);
            var group = kit.Find(groupName) ?? Group(groupName, kit);
            var pos = e["position"];
            var at = pos is JArray p3 ? new Vector3((float)p3[0], (float)p3[1], (float)p3[2])
                : new Vector3((float)pos["x"], (float)pos["y"], (float)pos["z"]);
            var holder = new GameObject(piece).transform;
            holder.SetParent(group, false);
            holder.SetPositionAndRotation(at, Quaternion.Euler(0, (float?)e["yaw"] ?? 0f, 0));
            var go = Object.Instantiate(source.gameObject, holder, false);
            go.name = piece;
            if (piece.StartsWith("AlcoveWall_") || piece.StartsWith("LowWall_1m") || piece.StartsWith("LowWall_2m"))
                RecessMortarEnds(go.GetComponent<MeshFilter>());
            // These layout entries use the assembly centre, not the individual hinge or roof pivot.
            bool assembled = piece == "Shed_Door" || piece == "Shed_Roof" || piece == "IceMachine_Lid";
            go.transform.localPosition = assembled ? source.localPosition : Vector3.zero;
            if (e["note"] == null) go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            // Keep the existing dusk-controlled points, just in front of the new lenses.
            if (piece == "Porch_Light_Lens")
            {
                int room = System.Array.FindIndex(DoorwayX, x => Mathf.Abs(x - at.x) < 1f);
                var point = root.Find($"Lights/Porch light {room + 1}");
                if (point) point.position = go.GetComponent<Renderer>().bounds.center + Vector3.back * .15f;
            }
            if (piece == "Street_Lamp_Lens")
            {
                // Reuse the dusk-controlled light belonging to this pole.
                var lamp = root.Find("Lights").GetComponentsInChildren<Light>(true)
                    .FirstOrDefault(l => l.name == "Sodium light" && Vector3.Distance(l.transform.position, at + Vector3.up * 5.2f) < 1f);
                if (lamp) lamp.transform.position = at + holder.rotation * new Vector3(0, 5.25f, .6f);
            }
            placed++;
        }
        return placed;
    }

    // BlockWalls.fbx has mortar and block caps on the same plane (z-fighting at wall ends, Dec 24). Recess only the
    // tall mortar faces, including split vertices along their edges, on the scene copy. Remove once the model is fixed.
    private static void RecessMortarEnds(MeshFilter filter)
    {
        if (!filter || !filter.sharedMesh) return;
        var mesh = filter.sharedMesh;
        var vertices = mesh.vertices;
        var ends = new HashSet<Vector3>();
        var indices = mesh.triangles;
        var bounds = mesh.bounds;
        for (int i = 0; i < indices.Length; i += 3)
        {
            var a = vertices[indices[i]];
            var b = vertices[indices[i + 1]];
            var c = vertices[indices[i + 2]];
            if (Mathf.Abs(Mathf.Abs(a.x - bounds.center.x) - bounds.extents.x) > .0001f ||
                Mathf.Abs(a.x - b.x) + Mathf.Abs(a.x - c.x) > .0001f) continue;
            if (Mathf.Max(a.y, b.y, c.y) - Mathf.Min(a.y, b.y, c.y) < .3f) continue;
            ends.Add(a);
            ends.Add(b);
            ends.Add(c);
        }
        if (ends.Count == 0) return;
        for (int i = 0; i < vertices.Length; i++)
            if (ends.Contains(vertices[i]))
                vertices[i].x = Mathf.MoveTowards(vertices[i].x, bounds.center.x, .003f);
        var copy = Object.Instantiate(mesh);
        copy.vertices = vertices;
        filter.sharedMesh = copy;
    }

    /// <summary>Hide the grey blockout under <paramref name="t"/>, leaving any Blender model already swapped in.</summary>
    private static void HideGrey(Transform t)
    {
        if (!t) return;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            bool model = false;
            for (var p = r.transform; p && p != t; p = p.parent)
                if (p.name.Contains("(model")) { model = true; break; }
            if (!model) r.enabled = false;
        }
    }

    // ------------------------------------------------------------------ group 1: clue items (after Clues())

    /// <summary>Guest log, receipt book, camera recorder and the loose nails by room 4.</summary>
    private static void KitClues(Transform clues)
    {
        if (!clues) return;
        const string office = KitArt + "OfficeClues/OfficeClues.fbx";
        // Reader's side is +Z at yaw 0: desk items face the traveller in line (south), the recorder faces into the room (east).
        foreach (var (grey, piece, at, yaw) in new[]
                 {
                     ("Guest log", "GuestLog", new Vector3(-9.3f, 1.10f, -6.15f), 180f),
                     ("Receipt book", "ReceiptBook", new Vector3(-7.9f, 1.10f, -6.3f), 180f),
                     ("Camera recorder", "CameraRecorder", new Vector3(-11f, 1.00f, -7.9f), 90f),
                 })
        {
            var g = clues.Find(grey);
            if (g && PlacePieces(office, g.parent, at, yaw, grey + " (model)", new[] { piece }))
                HideRenderers(g); // the grey box keeps the inspect component
        }

        const string nails = KitArt + "LooseNails/LooseNails.fbx";
        var loose = clues.Find("Loose nails by room 4");
        if (loose && AssetDatabase.LoadAssetAtPath<GameObject>(nails))
        {
            for (int i = 0; i < 6; i++)
                PlacePieces(nails, loose, new Vector3(5.7f + i * .23f, .12f, 7.15f + (i % 3) * .12f), i * 61f,
                    $"Loose nail {i + 1} (model)", new[] { $"LooseNail_{i + 1}" });
            foreach (Transform t in loose)
                if (t.name == "Loose nail") HideRenderers(t);
        }
    }
}
