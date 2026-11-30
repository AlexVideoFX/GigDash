Shader "GigDash/TwilightSky"
{
    Properties
    {
        _TopColor ("Top Sky Color", Color) = (0.12, 0.07, 0.28, 1)
        _MidColor ("Mid Sky Color", Color) = (0.23, 0.10, 0.24, 1)
        _HorizonColor ("Horizon Color", Color) = (0.36, 0.14, 0.33, 1)
        _BottomColor ("Bottom Color", Color) = (0.10, 0.05, 0.16, 1)
        _CloudColor ("Cloud Color", Color) = (0.30, 0.12, 0.38, 1)
        _StarColor ("Star Color", Color) = (1.0, 0.95, 0.76, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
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
                float4 positionHCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _MidColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half4 _CloudColor;
                half4 _StarColor;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float y = d.y;

                // Stepped 16-bit twilight sky gradient
                float yStep = floor(saturate(y * 1.4) * 14.0) / 14.0;
                half3 upper = yStep < 0.45
                    ? lerp(_HorizonColor.rgb, _MidColor.rgb, yStep / 0.45)
                    : lerp(_MidColor.rgb, _TopColor.rgb, (yStep - 0.45) / 0.55);

                half3 finalColor = y >= 0.0 ? upper : lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-y * 2.5));

                // Pixelated twilight cloud ribbons
                if (y > 0.03 && y < 0.52)
                {
                    float2 cuv = float2(d.x * 6.5 + _Time.y * 0.015, y * 10.0);
                    float2 ccell = floor(cuv * 6.0) / 6.0;
                    float wave = sin(ccell.x * 2.1) * 0.5 + cos(ccell.x * 4.7 + 1.3) * 0.35;
                    float band = smoothstep(0.20, 0.25, y + wave * 0.045) * (1.0 - smoothstep(0.32, 0.37, y + wave * 0.045));
                    finalColor = lerp(finalColor, _CloudColor.rgb, band * 0.55);
                }

                // Crisp pixel stars in upper sky (projected linearly so ortho FOV renders square pinpoint stars)
                if (y > 0.08)
                {
                    float2 suv = floor(float2(d.x * 170.0, d.y * 170.0));
                    float rnd = hash21(suv);
                    if (rnd > 0.9962)
                    {
                        half twinkle = 0.55h + 0.45h * sin(_Time.y * 3.0 + rnd * 60.0);
                        finalColor = lerp(finalColor, _StarColor.rgb * 1.2h, twinkle * 0.85h);
                    }
                }

                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }
    }
}
