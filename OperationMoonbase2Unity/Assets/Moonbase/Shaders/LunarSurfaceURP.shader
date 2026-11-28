Shader "OperationMoonbase/LunarSurfaceURP"
{
    Properties
    {
        _BaseMap ("Regolith Albedo", 2D) = "gray" {}
        _NormalMap ("Regolith Normal", 2D) = "bump" {}
        _RoughnessMap ("Regolith Roughness", 2D) = "white" {}
        _RockBaseMap ("Crater Basalt Albedo", 2D) = "gray" {}
        _RockNormalMap ("Crater Basalt Normal", 2D) = "bump" {}
        _BaseTint ("Regolith Tint", Color) = (0.76, 0.76, 0.78, 1)
        _RockTint ("Basalt Rock Tint", Color) = (0.70, 0.71, 0.74, 1)
        _UVScale ("Fine Regolith UV Scale", Float) = 2.4
        _MacroUVScale ("Macro Variation UV Scale", Float) = 0.18
        _RockUVScale ("Basalt Cliff UV Scale", Float) = 1.6
        _SlopeThreshold ("Slope Blend Threshold", Range(0.1, 0.99)) = 0.78
        _SlopeFalloff ("Slope Blend Falloff", Range(0.02, 0.6)) = 0.18
        _NormalStrength ("Normal Strength", Float) = 1.15
        _Roughness ("Roughness Multiplier", Range(0.5, 1.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 tangentWS   : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float  fogCoord    : TEXCOORD5;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_RoughnessMap);
            SAMPLER(sampler_RoughnessMap);
            TEXTURE2D(_RockBaseMap);
            TEXTURE2D(_RockNormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseTint;
                half4 _RockTint;
                float _UVScale;
                float _MacroUVScale;
                float _RockUVScale;
                float _SlopeThreshold;
                float _SlopeFalloff;
                float _NormalStrength;
                half _Roughness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = normInputs.tangentWS;
                OUT.bitangentWS = normInputs.bitangentWS;
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 fineUV = IN.uv * _UVScale;
                float2 macroUV = IN.uv * _MacroUVScale;
                float2 rockUV = IN.uv * _RockUVScale;

                half3 regSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, fineUV).rgb;
                half macroVal = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, macroUV).r;
                half3 regCol = regSample * lerp(0.72h, 1.28h, macroVal) * _BaseTint.rgb;

                half3 rockCol = SAMPLE_TEXTURE2D(_RockBaseMap, sampler_BaseMap, rockUV).rgb * _RockTint.rgb;

                float upDot = saturate(normalize(IN.normalWS).y);
                half slopeMask = (half)saturate((_SlopeThreshold - upDot) / max(0.001, _SlopeFalloff));

                half3 albedo = lerp(regCol, rockCol, slopeMask);

                half3 regN = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, fineUV), (half)_NormalStrength);
                half3 rockN = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormalMap, sampler_NormalMap, rockUV), (half)_NormalStrength);
                half3 nTS = normalize(lerp(regN, rockN, slopeMask));

                float3x3 tbn = float3x3(normalize(IN.tangentWS), normalize(IN.bitangentWS), normalize(IN.normalWS));
                float3 nWS = normalize(mul((float3)nTS, tbn));

                half roughSample = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, fineUV).r;
                half roughness = clamp(roughSample * _Roughness, 0.78h, 0.98h);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogCoord);
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = 1.0h - roughness;
                surfaceData.normalTS = nTS;
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                return col;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
