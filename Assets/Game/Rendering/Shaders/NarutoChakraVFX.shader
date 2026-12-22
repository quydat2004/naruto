Shader "Naruto/ChakraVFX"
{
    Properties
    {
        [HDR] _CoreColor("Core Color", Color) = (0.85, 0.98, 1.0, 1.0)
        [HDR] _RimColor("Rim / Swirl Color", Color) = (0.18, 0.72, 1.0, 1.0)
        _SwirlFreq("Swirl Frequency", Float) = 14.0
        _SwirlSpeed("Swirl Speed", Float) = 9.0
        _Alpha("Opacity", Range(0, 1)) = 0.88
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "ChakraAdditive"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RimColor;
                half _SwirlFreq;
                half _SwirlSpeed;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(abs(dot(n, v)));
                half fresnel = pow(1.0h - ndotv, 1.8h);

                float swirl = sin((input.uv.x * 6.28318 + input.uv.y * 2.5) * _SwirlFreq + _Time.y * _SwirlSpeed);
                float swirl2 = cos((input.uv.x * 6.28318 - input.uv.y * 3.8) * (_SwirlFreq * 0.7) - _Time.y * (_SwirlSpeed * 1.25));
                half band = saturate(0.5h + 0.35h * swirl + 0.25h * swirl2);

                half3 col = lerp(_RimColor.rgb, _CoreColor.rgb, pow(ndotv, 2.2h) * 0.85h + band * 0.35h);
                half alpha = saturate((0.35h + 0.65h * fresnel + 0.30h * band) * _Alpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
