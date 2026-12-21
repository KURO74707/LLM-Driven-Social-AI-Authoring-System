Shader "TeamBuilding/ToonLit"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        _Sway("Grass Sway", Float) = 0
        _BandSoftness("Band Softness (-1 uses style)", Range(-1, 0.25)) = -1
        _ShadowTint("Shadow Tint", Color) = (0.63, 0.66, 0.58, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _BaseColor, _ShadowTint;
                float _BandSoftness, _Sway;
            CBUFFER_END
            float4 _IslandBands, _IslandFog, _IslandFogColor;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vertex(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(position);
                if (_Sway > 0)
                {
                    float phase = dot(output.positionWS.xz, float2(.9, 1.4)) + _Time.y * 1.9;
                    output.positionWS.x += _Sway * uv.y * sin(phase);
                }
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.uv = TRANSFORM_TEX(uv, _BaseMap);
                return output;
            }

            float4 Fragment(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float nl = dot(normal, sun.direction);
                float soft = _BandSoftness < 0 ? _IslandBands.z : _BandSoftness;
                float2 thresholds = _IslandBands.xy;
                float2 bands = soft > 0 ? smoothstep(thresholds - soft, thresholds + soft, nl)
                                         : step(thresholds, nl);
                float direct = dot(bands, float2(0.22, 0.25)) * sun.shadowAttenuation;
                float3 lighting = _ShadowTint.rgb + direct * sun.color;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light light = GetAdditionalLight(lightIndex, input.positionWS);
                        lighting += light.color * light.distanceAttenuation * step(thresholds.x, dot(normal, light.direction));
                    LIGHT_LOOP_END
                #endif
                float3 albedo = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                float fog = saturate((distance(_WorldSpaceCameraPos, input.positionWS) - _IslandFog.x) * _IslandFog.y);
                return float4(lerp(albedo * lighting, _IslandFogColor.rgb, fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
