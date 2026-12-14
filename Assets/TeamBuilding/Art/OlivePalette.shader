Shader "Hidden/TeamBuilding/OlivePalette"
{
    Properties
    {
        _Palette("Palette", 2D) = "white" {}
        _Dither("Dither", Range(0,1)) = 0.5
        _FogOlive("Fog", Color) = (0.49, 0.56, 0.3, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D(_Palette);
            float4 _Palette_TexelSize, _FogOlive;
            float _Dither;

            static const int Bayer[16] = {
                 0,  8,  2, 10,
                12,  4, 14,  6,
                 3, 11,  1,  9,
                15,  7, 13,  5
            };

            float4 Fragment(Varyings input) : SV_Target
            {
                float3 rgb = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord).rgb;
                uint2 pixel = (uint2)input.positionCS.xy & 3;
                float offset = (Bayer[pixel.y * 4 + pixel.x] - 7.5) / 16.0;
                // Leave the flat horizon undisturbed. Match in approximate perceptual
                // space, weighting luminance while retaining red/teal/cream accents.
                float fade = saturate(length(rgb - _FogOlive.rgb) * 25);
                float3 value = sqrt(max(0, rgb)) + offset * _Dither * 0.15 * fade;
                float best = 1e6;
                float3 result = 0;
                for (int i = 0; i < (int)_Palette_TexelSize.z; i++)
                {
                    float3 candidate = LOAD_TEXTURE2D(_Palette, int2(i, 0)).rgb;
                    float3 delta = value - sqrt(candidate);
                    float luminance = dot(delta, float3(0.2126, 0.7152, 0.0722));
                    float score = dot(delta, delta) + 1.5 * luminance * luminance;
                    if (score < best)
                    {
                        result = candidate;
                        best = score;
                    }
                }
                return float4(result, 1);
            }
            ENDHLSL
        }
    }
}
