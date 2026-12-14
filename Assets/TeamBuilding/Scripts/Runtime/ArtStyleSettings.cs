using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Team Building/Art Style")]
public sealed class ArtStyleSettings : ScriptableObject
{
    public bool pixelLook = true;
    [Range(180, 360)] public int renderHeight = 270;
    [Range(0, 1)] public float ditherStrength = .5f;
    public Texture2D palette;
    public Shader paletteShader, toonShader;
    public Color fogColor = new Color32(125, 142, 77, 255);
    [Min(0)] public float fogStart = 12, fogEnd = 35;
    [Min(1)] public float shadowDistance = 40;
    [Range(0, 1)] public float lowerBand = .18f, upperBand = .66f;
    [Range(0, .25f)] public float bandSoftness = .035f;

    [Header("Camp and cast")]
    [Range(0, 1000)] public int grassClumps = 360;
    [Range(.1f, .8f)] public float grassHeight = .43f;
    [Range(0, .2f)] public float sway = .06f;
    public Color grassColor = new Color32(126, 160, 71, 255);
    [Range(1, 1.5f)] public float headScale = 1.35f;
    [Range(1, 1.5f)] public float playerHeadScale = 1.12f;
    [Range(.75f, 1)] public float jacketHeight = .84f;

    [Serializable]
    public struct Swatch
    {
        public string materialName;
        public Color color;
    }

    public Swatch[] swatches = Array.Empty<Swatch>();
    public Color evidence = new Color32(154, 90, 60, 255);

    public Color BaseColor(Material source)
    {
        foreach (var swatch in swatches)
            if (swatch.materialName == source.name) return swatch.color;
        return source.color;
    }
}
