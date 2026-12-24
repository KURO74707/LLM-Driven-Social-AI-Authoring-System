using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ground paint brush for the motel (Dec 24, Emily: mix water and pavement texture to hide the repeating pavement and
/// add variation). Paints a world-space mask over the whole lot that the "TeamBuilding/Ground Paint" shader reads:
/// R = wet, G = puddle (water), B = grime. Open it from Team Building > Motel Sandbox > Ground Paint, tick Painting,
/// then drag in the Scene view (Shift+drag erases). The mask is its own PNG, so a scene rebuild keeps the painting.
/// </summary>
public sealed class MotelGroundPaint : EditorWindow
{
    public const string Folder = "Assets/TeamBuilding/Art/GroundPaint";
    public const string MaskPath = Folder + "/GroundPaintMask.png";
    public const string MaterialPath = Folder + "/MotelGround_Paint.mat";
    public const int MaskSize = 1024;
    // World area the mask covers: x -20..20 (the road's length), z -18..14 (road to the back of the rooms).
    public static readonly Vector4 MaskRect = new(-20f, -18f, 40f, 32f);

    private enum Layer { Wet, Puddle, Grime }

    private bool painting;
    private Layer layer = Layer.Wet;
    private float radius = 1.2f;
    private float strength = .35f;
    private float softness = .7f;
    private Texture2D mask;
    private Color32[] pixels;
    private bool dirty;
    private Vector3 lastHit;
    private bool hasHit;

    [MenuItem("Team Building/Motel Sandbox/Ground Paint")]
    private static void Open() => GetWindow<MotelGroundPaint>("Ground Paint");

    private void OnEnable() => SceneView.duringSceneGui += OnScene;

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnScene;
        Save();
        RestoreAsset();
    }

    /// <summary>Point the material back at the saved mask asset (the in-memory preview copy must never be saved into it).</summary>
    private void RestoreAsset()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat) mat.SetTexture("_PaintMask", AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath));
        if (mask) DestroyImmediate(mask);
        mask = null;
        pixels = null;
    }

    private void OnGUI()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!mat)
        {
            EditorGUILayout.HelpBox("No ground paint material yet. Run Team Building > Motel Sandbox > Build Motel Sandbox (v1 playable) with the Blender ground imported.", MessageType.Info);
            return;
        }
        bool was = painting;
        painting = EditorGUILayout.Toggle("Painting (drag in Scene)", painting);
        if (was && !painting) { Save(); RestoreAsset(); }
        layer = (Layer)GUILayout.Toolbar((int)layer, new[] { "Wet", "Puddle", "Grime" });
        radius = EditorGUILayout.Slider("Brush size (m)", radius, .2f, 6f);
        strength = EditorGUILayout.Slider("Strength", strength, .02f, 1f);
        softness = EditorGUILayout.Slider("Soft edge", softness, 0f, 1f);
        EditorGUILayout.HelpBox("Drag to paint, Shift+drag to erase. Painting is saved to " + MaskPath + " and survives rebuilds.", MessageType.None);

        EditorGUILayout.Space();
        if (GUILayout.Button("Add random variation (wet patches + grime)")) { Load(); Scatter(); }
        if (GUILayout.Button("Clear this layer") && EditorUtility.DisplayDialog("Ground Paint", $"Clear the {layer} layer?", "Clear", "Cancel"))
        {
            Load();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Set(pixels[i], 0);
            Push();
        }
        using (new EditorGUI.DisabledScope(!dirty))
            if (GUILayout.Button("Save now")) Save();
    }

    private void OnScene(SceneView view)
    {
        if (!painting) return;
        var e = Event.current;
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        hasHit = Physics.Raycast(ray, out var hit, 500f) || new Plane(Vector3.up, Vector3.zero).Raycast(ray, out _);
        if (hasHit) lastHit = hit.collider ? hit.point : ray.GetPoint(Raycast(ray));
        if (hasHit)
        {
            Handles.color = e.shift ? new Color(1f, .4f, .3f) : LayerColor();
            Handles.DrawWireDisc(lastHit + Vector3.up * .02f, Vector3.up, radius);
            Handles.DrawWireDisc(lastHit + Vector3.up * .02f, Vector3.up, radius * (1f - softness));
            view.Repaint();
        }

        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && !e.alt && hasHit)
        {
            Load();
            Stamp(lastHit, e.shift);
            e.Use();
        }
        if (e.type == EventType.MouseUp && e.button == 0 && dirty) Save();
    }

    private static float Raycast(Ray ray) => new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var d) ? d : 0f;

    private Color LayerColor() => layer switch
    {
        Layer.Wet => new Color(.4f, .7f, 1f),
        Layer.Puddle => new Color(.2f, .9f, 1f),
        _ => new Color(.9f, .75f, .4f),
    };

    // ------------------------------------------------------------------ mask

    /// <summary>Make the mask PNG (blank) if it isn't there yet. Never overwrites an existing painting.</summary>
    public static Texture2D EnsureMask()
    {
        if (!File.Exists(MaskPath))
        {
            Directory.CreateDirectory(Folder);
            var blank = new Texture2D(MaskSize, MaskSize, TextureFormat.RGBA32, false, true);
            var px = new Color32[MaskSize * MaskSize];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 255);
            blank.SetPixels32(px);
            File.WriteAllBytes(MaskPath, blank.EncodeToPNG());
            Object.DestroyImmediate(blank);
            AssetDatabase.ImportAsset(MaskPath);
        }
        if (AssetImporter.GetAtPath(MaskPath) is TextureImporter ti &&
            (ti.sRGBTexture || ti.wrapMode != TextureWrapMode.Clamp || ti.textureCompression != TextureImporterCompression.Uncompressed || ti.mipmapEnabled))
        {
            ti.sRGBTexture = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
    }

    private void Load()
    {
        if (mask != null && pixels != null) return;
        EnsureMask();
        mask = new Texture2D(MaskSize, MaskSize, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, name = "Ground paint (editing)" };
        mask.LoadImage(File.ReadAllBytes(MaskPath));
        pixels = mask.GetPixels32();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat) mat.SetTexture("_PaintMask", mask); // live preview while painting
    }

    private Color32 Set(Color32 c, byte v)
    {
        switch (layer)
        {
            case Layer.Wet: c.r = v; break;
            case Layer.Puddle: c.g = v; break;
            default: c.b = v; break;
        }
        return c;
    }

    private byte Get(Color32 c) => layer == Layer.Wet ? c.r : layer == Layer.Puddle ? c.g : c.b;

    private void Stamp(Vector3 world, bool erase) => Stamp(world, radius, erase ? -strength : strength);

    private void Stamp(Vector3 world, float r, float amount)
    {
        float texPerMetre = MaskSize / MaskRect.z;
        float cx = (world.x - MaskRect.x) * texPerMetre;
        float cy = (world.z - MaskRect.y) / MaskRect.w * MaskSize;
        float rx = r * texPerMetre, ry = r / MaskRect.w * MaskSize;
        int x0 = Mathf.Max(0, (int)(cx - rx)), x1 = Mathf.Min(MaskSize - 1, (int)(cx + rx));
        int y0 = Mathf.Max(0, (int)(cy - ry)), y1 = Mathf.Min(MaskSize - 1, (int)(cy + ry));
        float hard = 1f - softness;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float d = Mathf.Sqrt(Mathf.Pow((x - cx) / rx, 2) + Mathf.Pow((y - cy) / ry, 2));
            if (d > 1f) continue;
            float falloff = d <= hard ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (d - hard) / Mathf.Max(.001f, 1f - hard));
            int i = y * MaskSize + x;
            float v = Get(pixels[i]) / 255f + amount * falloff;
            pixels[i] = Set(pixels[i], (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f));
        }
        Push();
    }

    private void Push()
    {
        mask.SetPixels32(pixels);
        mask.Apply(false);
        dirty = true;
        Repaint();
    }

    /// <summary>Soft wet patches and grime spread over the lot, to break up the tiling in one click.</summary>
    private void Scatter()
    {
        var keep = layer;
        var rng = new System.Random();
        layer = Layer.Wet;
        for (int i = 0; i < 26; i++)
            Stamp(new Vector3(MaskRect.x + (float)rng.NextDouble() * MaskRect.z, 0, MaskRect.y + (float)rng.NextDouble() * MaskRect.w),
                .8f + (float)rng.NextDouble() * 2.2f, .25f + (float)rng.NextDouble() * .35f);
        layer = Layer.Grime;
        for (int i = 0; i < 40; i++)
            Stamp(new Vector3(MaskRect.x + (float)rng.NextDouble() * MaskRect.z, 0, MaskRect.y + (float)rng.NextDouble() * MaskRect.w),
                .5f + (float)rng.NextDouble() * 1.8f, .15f + (float)rng.NextDouble() * .3f);
        layer = keep;
        Save();
    }

    private void Save()
    {
        if (!dirty || mask == null) return;
        File.WriteAllBytes(MaskPath, mask.EncodeToPNG());
        AssetDatabase.ImportAsset(MaskPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat) { mat.SetTexture("_PaintMask", AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath)); EditorUtility.SetDirty(mat); }
        AssetDatabase.SaveAssets();
        dirty = false;
        // Keep editing from the in-memory copy; re-point the preview at it.
        if (mat && painting) mat.SetTexture("_PaintMask", mask);
    }
}
