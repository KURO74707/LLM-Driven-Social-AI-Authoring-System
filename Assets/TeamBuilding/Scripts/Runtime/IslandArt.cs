using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.Experimental.Rendering;

// Both island days share the same DayOneAsset. Swap shared materials only for
// this scene at play time so the source assets and comparison view stay intact.
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(Camera))]
public sealed class IslandArt : MonoBehaviour
{
    private ArtStyleSettings style;
    private Camera view;
    private UniversalAdditionalCameraData cameraData;
    private Light sun;
    private LightShadows shadows;
    private bool post, msaa, hdr;
    private float far;
    private Color sky;
    private CameraClearFlags clear;
    private RawImage display;
    private RenderTexture target;
    private readonly Dictionary<MeshRenderer, Material> originals = new();
    private readonly Dictionary<Material, Material> materials = new();
    private Material evidence;
    private (Texture2D palette, float dither, Color fog, Vector3 distances, Vector3 bands, Color evidence) applied;
    private IslandGrass grass;
    private readonly List<(Transform part, Vector3 scale, Vector3 position)> costume = new();
    public Material PalettePass { get; private set; }

    public void Initialize(ArtStyleSettings settings)
    {
        style = settings;
        view = GetComponent<Camera>();
        cameraData = view.GetUniversalAdditionalCameraData();
        post = cameraData.renderPostProcessing;
        sky = view.backgroundColor;
        clear = view.clearFlags;
        msaa = view.allowMSAA;
        hdr = view.allowHDR;
        far = view.farClipPlane;
        Update();
    }

    private void Apply()
    {
        PalettePass = new Material(style.paletteShader);
        cameraData.renderPostProcessing = view.allowMSAA = view.allowHDR = false;
        view.clearFlags = CameraClearFlags.SolidColor;
        evidence = new Material(style.toonShader);
        // Clues must stay rust even on their unlit side.
        evidence.SetColor("_ShadowTint", new Color(.88f, .86f, .84f));
        Transform camp = null, trail = null;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var light in root.GetComponentsInChildren<Light>())
                if (light.type == LightType.Directional) sun = light;
            Style(root);
        }
        if (sun)
        {
            shadows = sun.shadows;
            sun.shadows = LightShadows.Hard;
        }
        foreach (var mesh in originals.Keys)
        {
            if (mesh.name == "Camp clearing") camp = mesh.transform;
            if (mesh.name == "Haul route") trail = mesh.transform;
        }

        if (camp && trail && style.grassClumps > 0) grass = new IslandGrass(style, camp, trail);

        var canvas = new GameObject("Island pixels", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MinValue;
        display = new GameObject("World", typeof(RawImage)).GetComponent<RawImage>();
        display.raycastTarget = false;
        var rect = display.rectTransform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>Call after spawning a prop or clue. Enabling the look also scans the whole scene.</summary>
    public void Style(GameObject root)
    {
        if (!PalettePass || !root || root.scene != gameObject.scene) return;
        foreach (var mesh in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var source = mesh.sharedMaterial;
            if (!source || mesh.TryGetComponent<TextMesh>(out _) || !originals.TryAdd(mesh, source)) continue;
            if (mesh.transform.parent && mesh.transform.parent.name == "Body")
                StyleCostume(mesh.transform);
            if (mesh.GetComponentInParent<EvidencePickup>(true))
            {
                mesh.sharedMaterial = evidence;
                continue;
            }
            if (!materials.TryGetValue(source, out var toon))
            {
                toon = new Material(style.toonShader) { name = "Toon " + source.name };
                toon.SetColor("_BaseColor", style.BaseColor(source));
                toon.SetTexture("_BaseMap", source.mainTexture);
                materials.Add(source, toon);
            }
            mesh.sharedMaterial = toon;
        }
    }

    // Leave the head centre (perception target), agent and motor untouched.
    private void StyleCostume(Transform part)
    {
        // The foreground avatar occupies more of the frame at shoulder distance.
        float headScale = part.GetComponentInParent<PlayerController>() ? style.playerHeadScale : style.headScale;
        costume.Add((part, part.localScale, part.localPosition));
        switch (part.name)
        {
            case "Head":
                part.localScale *= headScale;
                break;
            case "Visor":
                part.localPosition += Vector3.forward * (part.localPosition.z * (headScale - 1));
                part.localScale *= headScale;
                break;
            case "Jacket":
                float shrink = part.localScale.y * (1 - style.jacketHeight);
                part.localScale -= Vector3.up * shrink;
                part.localPosition -= Vector3.up * shrink;
                break;
        }
    }

    private void Update()
    {
        if (!style || !style.pixelLook || !style.palette)
        {
            if (PalettePass) Restore();
            return;
        }
        if (!PalettePass) Apply();
        int height = Mathf.Clamp(style.renderHeight, 180, 360);
        int width = Mathf.Max(1, Mathf.RoundToInt(height * (float)Screen.width / Mathf.Max(1, Screen.height)));
        if (!target || target.width != width || target.height != height)
        {
            if (target)
            {
                view.targetTexture = null;
                Destroy(target);
            }
            target = new RenderTexture(width, height, GraphicsFormat.R8G8B8A8_SRGB,
                GraphicsFormat.D24_UNorm_S8_UInt)
            {
                name = "Island low resolution", filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp, antiAliasing = 1
            };
            view.targetTexture = target;
            display.texture = target;
        }
        var distances = new Vector3(style.fogStart, style.fogEnd, style.shadowDistance);
        var bands = new Vector3(style.lowerBand, style.upperBand, style.bandSoftness);
        var current = (style.palette, style.ditherStrength, style.fogColor, distances, bands, style.evidence);
        if (applied == current) return;
        applied = current;
        view.backgroundColor = style.fogColor;
        // URP clamps main-light shadow distance to the camera far plane.
        view.farClipPlane = Mathf.Max(style.fogEnd + 1, style.shadowDistance);
        PalettePass.SetTexture("_Palette", style.palette);
        PalettePass.SetFloat("_Dither", style.ditherStrength);
        PalettePass.SetColor("_FogOlive", style.fogColor);
        evidence.SetColor("_BaseColor", style.evidence);
        Shader.SetGlobalColor("_IslandFogColor", style.fogColor.linear);
        Shader.SetGlobalVector("_IslandFog", new Vector4(style.fogStart,
            1 / Mathf.Max(.01f, style.fogEnd - style.fogStart), 0, 0));
        Shader.SetGlobalVector("_IslandBands", bands);
    }

    private void OnDisable()
    {
        if (PalettePass) Restore();
    }

    private void Restore()
    {
        view.targetTexture = null;
        view.backgroundColor = sky;
        view.clearFlags = clear;
        view.allowMSAA = msaa;
        view.allowHDR = hdr;
        view.farClipPlane = far;
        cameraData.renderPostProcessing = post;
        if (sun) sun.shadows = shadows;
        foreach (var (mesh, source) in originals)
            if (mesh) mesh.sharedMaterial = source;
        originals.Clear();
        foreach (var (part, scale, position) in costume)
        {
            if (!part) continue;
            part.localScale = scale;
            part.localPosition = position;
        }
        costume.Clear();
        grass?.Release();
        grass = null;
        foreach (var toon in materials.Values) Destroy(toon);
        materials.Clear();
        Destroy(evidence);
        Destroy(PalettePass);
        PalettePass = null;
        applied = default;
        Destroy(target);
        target = null;
        if (!display) return;
        display.transform.parent.gameObject.SetActive(false);
        Destroy(display.transform.parent.gameObject);
    }
}
