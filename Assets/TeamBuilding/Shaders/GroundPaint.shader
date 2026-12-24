// Motel ground with a painted mask (Dec 24, Emily: mix water and pavement to hide the repeating pavement and vary
// the ground). The mask is a world-space texture over the whole lot, so paint is smooth whatever the tile vertex
// count, carries across tile joins, and lives in its own asset that survives scene rebuilds.
//   Mask R = wet (darker, glossier)   G = puddle (water texture, mirror-smooth, flat)   B = grime (darker tint)
// Painted with Team Building > Motel Sandbox > Ground Paint.
Shader "TeamBuilding/Ground Paint"
{
    Properties
    {
        [MainTexture] _BaseMap ("Pavement", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _Smoothness ("Smoothness", Range(0, 1)) = .35
        _OcclusionMap ("Occlusion", 2D) = "white" {}

        _WaterMap ("Water texture", 2D) = "white" {}
        _WaterColor ("Water tint (alpha = how much it covers the pavement)", Color) = (1, 1, 1, 1)
        [Normal] _WaterBumpMap ("Water normal (OpenGL, world XZ)", 2D) = "bump" {}
        _WaterBumpScale ("Water normal strength", Float) = 1
        _WaterTiling ("Water texture size (m)", Float) = 3
        _WetDarken ("Wet darkening", Range(0, 1)) = .45
        _WetSmoothness ("Wet smoothness", Range(0, 1)) = .75
        _PuddleSmoothness ("Puddle smoothness", Range(0, 1)) = .95
        _GrimeColor ("Grime tint", Color) = (.55, .5, .44, 1)

        _PaintMask ("Paint mask (R wet, G puddle, B grime)", 2D) = "black" {}
        _MaskRect ("Mask area: x0, z0, width, depth (m)", Vector) = (-20, -18, 40, 32)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _BumpMap_ST;
            half _BumpScale;
            float4 _MetallicGlossMap_ST;
            half _Smoothness;
            float4 _OcclusionMap_ST;
            float4 _WaterMap_ST;
            half4 _WaterColor;
            float _WaterTiling;
            half _WaterBumpScale;
            half _WetDarken;
            half _WetSmoothness;
            half _PuddleSmoothness;
            half4 _GrimeColor;
            float4 _PaintMask_ST;
            float4 _MaskRect;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_WaterMap);         SAMPLER(sampler_WaterMap);
            TEXTURE2D(_WaterBumpMap);     SAMPLER(sampler_WaterBumpMap);
            TEXTURE2D(_PaintMask);        SAMPLER(sampler_PaintMask);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float2 maskUV = (i.positionWS.xz - _MaskRect.xy) / max(_MaskRect.zw, 0.01);
                half4 mask = SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, saturate(maskUV));
                half puddle = mask.g;
                half wet = saturate(mask.r + puddle);

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                albedo.rgb = lerp(albedo.rgb, albedo.rgb * _GrimeColor.rgb, mask.b);
                albedo.rgb *= lerp(1.0h, 1.0h - _WetDarken, wet);
                float2 waterUV = i.positionWS.xz / max(_WaterTiling, 0.01);
                half4 water = SAMPLE_TEXTURE2D(_WaterMap, sampler_WaterMap, waterUV) * _WaterColor;
                albedo.rgb = lerp(albedo.rgb, water.rgb, puddle * water.a); // texture alpha: deep water hides more pavement

                half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv);
                half smoothness = mg.a * _Smoothness;
                smoothness = lerp(smoothness, _WetSmoothness, mask.r);
                smoothness = lerp(smoothness, _PuddleSmoothness, puddle);

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv),
                    _BumpScale * (1.0h - puddle * .9h) * (1.0h - mask.r * .35h));
                half3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(i.tangentWS.xyz, bitangent, i.normalWS)));
                // Puddle ripples: the water normal map runs x along world X and y along world Z (flat ground).
                half3 wn = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaterBumpMap, sampler_WaterBumpMap, waterUV), _WaterBumpScale);
                normalWS = NormalizeNormalPerPixel(lerp(normalWS, normalize(half3(wn.x, wn.z, wn.y)), puddle));

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normalWS;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.fogFactor;
                input.bakedGI = SampleSH(normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo.rgb;
                s.metallic = mg.r * (1.0h - puddle);
                s.smoothness = saturate(smoothness);
                s.normalTS = normalTS;
                s.occlusion = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).g;
                s.alpha = 1;

                half4 color = UniversalFragmentPBR(input, s);
                color.rgb = MixFog(color.rgb, i.fogFactor);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        // Shadows and depth come from URP's Lit shader (the ground is flat and opaque).
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
