Shader "OperationMoonbase/LunarSpaceSkyURP"
{
    Properties
    {
        _StarDensity ("Star Grid Scale", Float) = 160.0
        _StarIntensity ("Star Brightness", Float) = 1.8
        _SpaceTint ("Deep Space Base", Color) = (0.002, 0.003, 0.006, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS      : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _StarDensity;
                float _StarIntensity;
                half4 _SpaceTint;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * float3(443.8975, 397.2973, 491.1871));
                p += dot(p, p.yxz + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            half StarLayer(float3 dir, float scale, float threshold)
            {
                float3 scaled = dir * scale;
                float3 cell = floor(scaled);
                float3 local = frac(scaled) - 0.5;
                float3 rnd = Hash33(cell);
                float seed = rnd.x;
                if (seed < threshold) return 0.0h;

                float3 offset = (rnd - 0.5) * 0.65;
                float dist = length(local - offset);
                float bright = saturate((seed - threshold) / (1.0 - threshold));
                return (half)(smoothstep(0.16, 0.01, dist) * bright * bright);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dirOS);
                half s1 = StarLayer(dir, _StarDensity, 0.965);
                half s2 = StarLayer(dir + 0.37, _StarDensity * 0.52, 0.985) * 1.6h;

                float3 colTint = lerp(half3(0.75, 0.85, 1.0), half3(1.0, 0.90, 0.78), Hash31(floor(dir * _StarDensity)));
                float band = pow(1.0 - abs(dot(dir, normalize(float3(0.3, 0.75, 0.55)))), 4.0);
                half3 space = _SpaceTint.rgb + half3(0.005, 0.007, 0.014) * (half)band;
                half3 stars = colTint * ((s1 + s2) * (half)_StarIntensity);
                return half4(space + stars, 1.0h);
            }
            ENDHLSL
        }
    }
}
