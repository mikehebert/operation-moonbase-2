Shader "OperationMoonbase/EarthPlanetURP"
{
    Properties
    {
        _BaseMap ("Earth Equirectangular Albedo", 2D) = "blue" {}
        _AtmoColor ("Atmosphere Rim Color", Color) = (0.24, 0.68, 1.45, 1.0)
        _AtmoPower ("Atmosphere Rim Power", Range(1.0, 8.0)) = 3.2
        _NightCityGlow ("Night Side Ambient Floor", Range(0.0, 0.25)) = 0.04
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _AtmoColor;
                float _AtmoPower;
                float _NightCityGlow;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight();

                half ndotl = saturate(dot(nWS, mainLight.direction));
                half3 lit = albedo * (mainLight.color * ndotl * 1.35h + (half)_NightCityGlow);

                half rim = pow(1.0h - saturate(dot(nWS, vWS)), (half)_AtmoPower);
                half3 atmo = _AtmoColor.rgb * rim * (0.28h + 0.85h * ndotl);

                return half4(lit + atmo, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
