Shader "GigDash/RooftopBrick"
{
    Properties
    {
        _BaseColor ("Brick Color", Color) = (0.49, 0.32, 0.47, 1)
        _AltBrickColor ("Alt Brick Color", Color) = (0.40, 0.25, 0.40, 1)
        _MortarColor ("Mortar Color", Color) = (0.16, 0.08, 0.22, 1)
        _BrickScale ("Brick Scale", Vector) = (1.4, 2.8, 0, 0)
        _OutlineColor ("Outline Color", Color) = (0.10, 0.05, 0.12, 1)
        _OutlineWidth ("Outline Width (px)", Range(0, 6)) = 2.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "BrickForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _AltBrickColor;
                half4 _MortarColor;
                float4 _BrickScale;
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(input.normalOS);
                o.positionHCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = norm.normalWS;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xy * _BrickScale.xy;
                float row = floor(p.y);
                p.x += (fmod(abs(row), 2.0) >= 1.0) ? 0.5 : 0.0;
                float col = floor(p.x);
                float2 cell = frac(p);

                float mortar = step(0.08, cell.x) * step(0.12, cell.y);
                float alt = frac(sin(col * 12.9898 + row * 78.233) * 43758.5453) > 0.55 ? 1.0 : 0.0;
                half3 brickCol = lerp(_BaseColor.rgb, _AltBrickColor.rgb, alt);
                half3 albedo = lerp(_MortarColor.rgb, brickCol, mortar);

                Light mainLight = GetMainLight();
                half ndotl = dot(normalize(input.normalWS), mainLight.direction);
                half cel = smoothstep(-0.05h, 0.05h, ndotl);
                half3 finalCol = lerp(albedo * 0.68h, albedo * mainLight.color, cel);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "BrickOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionHCS : SV_POSITION; };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; half4 _AltBrickColor; half4 _MortarColor; float4 _BrickScale;
                half4 _OutlineColor; float _OutlineWidth;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o;
                float4 clipPos = TransformObjectToHClip(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 normalCS = TransformWorldToHClipDir(normalWS);
                clipPos.xy += normalize(normalCS.xy + 1e-5) / _ScreenParams.xy * _OutlineWidth * clipPos.w * 2.0;
                o.positionHCS = clipPos;
                return o;
            }

            half4 frag(Varyings input) : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
}
