using UnityEngine.Rendering.Universal;

// Keep URP's Render Graph implementation, but never enqueue it for other scenes,
// the Scene view, or a gameplay camera in comparison mode.
public sealed class IslandPaletteFeature : FullScreenPassRendererFeature
{
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        var camera = renderingData.cameraData.camera;
        if (!camera.targetTexture || !camera.TryGetComponent<IslandArt>(out var art) ||
            !art.PalettePass) return;

        passMaterial = art.PalettePass;
        base.AddRenderPasses(renderer, ref renderingData);
        passMaterial = null;
    }
}
