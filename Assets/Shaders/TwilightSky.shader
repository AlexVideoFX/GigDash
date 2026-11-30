Shader "GigDash/TwilightSky"
{
    Properties
    {
        _TopColor ("Top Sky Color", Color) = (0.23, 0.10, 0.24, 1)
        _HorizonColor ("Horizon Color", Color) = (0.36, 0.14, 0.33, 1)
        _BottomColor ("Bottom Color", Color) = (0.14, 0.06, 0.16, 1)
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
                half4 _HorizonColor;
                half4 _BottomColor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float y = normalize(input.dir).y;
                half3 upper = lerp(_HorizonColor.rgb, _TopColor.rgb, saturate(y * 1.8));
                half3 finalColor = y >= 0.0 ? upper : lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-y * 2.0));
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }
    }
}
