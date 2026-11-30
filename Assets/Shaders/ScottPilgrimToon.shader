Shader "GigDash/ScottPilgrimToon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.27, 0.88, 0.61, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.21, 0.11, 0.29, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _CelThreshold ("Cel Threshold", Range(-1, 1)) = 0.0
        _CelSmoothness ("Cel Smoothness", Range(0.001, 0.1)) = 0.02
        _RimColor ("Rim Color", Color) = (0.97, 0.87, 0.28, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.22
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _OutlineColor ("Outline Color", Color) = (0.10, 0.05, 0.12, 1)
        _OutlineWidth ("Outline Width (px)", Range(0, 8)) = 2.5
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
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowTint;
                float4 _BaseMap_ST;
                half _CelThreshold;
                half _CelSmoothness;
                half4 _RimColor;
                half _RimStrength;
                half4 _EmissionColor;
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionHCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 litColor = _BaseColor.rgb * tex.rgb;
                half3 shadowColor = litColor * 0.48h + litColor * _ShadowTint.rgb * 0.65h;

                float3 normalWS = normalize(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half ndotl = dot(normalWS, mainLight.direction);
                half lightFactor = ndotl * mainLight.shadowAttenuation;
                half celBand = smoothstep(_CelThreshold - _CelSmoothness, _CelThreshold + _CelSmoothness, lightFactor);

                half3 color = lerp(shadowColor, litColor * mainLight.color, celBand);

                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = 1.0h - saturate(dot(normalWS, viewDir));
                half rimBand = smoothstep(0.66h, 0.72h, rim) * celBand;
                color += _RimColor.rgb * rimBand * _RimStrength;
                color += _EmissionColor.rgb;

                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ComicOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowTint;
                float4 _BaseMap_ST;
                half _CelThreshold;
                half _CelSmoothness;
                half4 _RimColor;
                half _RimStrength;
                half4 _EmissionColor;
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                float4 clipPos = TransformObjectToHClip(input.positionOS.xyz);
                if (_OutlineWidth > 0.01)
                {
                    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                    float3 normalCS = TransformWorldToHClipDir(normalWS);
                    float2 offset = normalize(normalCS.xy + 1e-5) / _ScreenParams.xy * _OutlineWidth * clipPos.w * 2.0;
                    clipPos.xy += offset;
                }
                output.positionHCS = clipPos;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
