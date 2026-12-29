Shader "Naruto/ChakraVFX"
{
    Properties
    {
        [HDR] _CoreColor("Core Color", Color) = (1.6, 2.2, 2.5, 1.0)
        [HDR] _RimColor("Rim / Swirl Color", Color) = (0.18, 1.15, 2.2, 1.0)
        _SwirlFreq("Swirl Frequency", Float) = 18.0
        _SwirlSpeed("Swirl Speed", Float) = 16.0
        _Alpha("Opacity", Range(0, 1)) = 0.94
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }

        // Pass 1: Daylight-Readable Saturated Cobalt-Azure Alpha Shell (keeps Rasengan RICH BLUE even against bright sunlit roads!)
        Pass
        {
            Name "ChakraDaylightBody"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment FragBody
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RimColor;
                half _SwirlFreq;
                half _SwirlSpeed;
                half _Alpha;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            half4 FragBody(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(abs(dot(n, v)));
                half fresnel = pow(1.0h - ndotv, 1.55h);
                float u = input.uv.x * 6.28318;
                float vv = input.uv.y * 6.28318;
                float s1 = sin(u * _SwirlFreq + vv * 6.0 + _Time.y * _SwirlSpeed);
                float s2 = cos(u * (_SwirlFreq * 0.65) - vv * 8.0 - _Time.y * (_SwirlSpeed * 1.35));
                half swirl = smoothstep(-0.15h, 0.72h, (half)(0.5h * s1 + 0.5h * s2));
                // Deep vivid anime cobalt-sapphire base so bright sunlight NEVER washes Rasengan into white!
                half3 deepCobalt = _RimColor.rgb * half3(0.28h, 0.52h, 0.85h);
                half3 electricCyan = _RimColor.rgb * half3(0.62h, 0.92h, 1.15h);
                half3 col = lerp(deepCobalt, electricCyan, swirl * 0.72h + fresnel * 0.45h);
                half alpha = saturate((0.36h + 0.44h * fresnel + 0.28h * swirl) * _Alpha * 0.82h);
                return half4(col, alpha);
            }
            ENDHLSL
        }

        // Pass 2: Blazing Luminous Cyan-White Spiral Wind-Chakra Currents (HDR Core & Filaments!)
        Pass
        {
            Name "ChakraAdditive"
            Tags { "LightMode"="UniversalForward" }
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
                half fresnel = pow(1.0h - ndotv, 2.0h);

                float u = input.uv.x * 6.28318;
                float vv = input.uv.y * 6.28318;
                float s1 = sin(u * _SwirlFreq + vv * 5.0 + _Time.y * _SwirlSpeed);
                float s2 = cos(u * (_SwirlFreq * 0.72) - vv * 7.0 - _Time.y * (_SwirlSpeed * 1.45));
                float s3 = sin((u - vv * 1.2) * (_SwirlFreq * 1.40) + _Time.y * (_SwirlSpeed * 1.90));
                half vortex = saturate(0.38h + 0.36h * s1 + 0.30h * s2 + 0.24h * s3);
                half streak = smoothstep(0.62h, 0.92h, vortex);

                half coreGlow = pow(ndotv, 3.2h);
                half3 col = lerp(_RimColor.rgb * 0.85h, _CoreColor.rgb, saturate(coreGlow * 0.65h + streak * 0.85h));
                col *= (0.45h + 0.95h * streak + 0.65h * fresnel);

                half alpha = saturate((0.18h + 0.58h * fresnel + 0.68h * streak) * _Alpha * 0.78h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
