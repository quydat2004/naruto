Shader "Naruto/VerticalSlice/AnimePanoramicSkybox"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Painted Sky Panorama (2:1)", 2D) = "white" {}
        _Tint ("Sky Tint", Color) = (1, 1, 1, 1)
        _Exposure ("Exposure", Range(0.5, 2.5)) = 1.12
        _Rotation ("Yaw Offset (Deg)", Range(0, 360)) = 22.0
        _CloudDriftSpeed ("Gentle Cloud Drift (Deg/s)", Range(0, 2.0)) = 0.22
        _HorizonColor ("Lower Horizon Blend", Color) = (0.86, 0.90, 0.94, 1)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Exposure;
                float _Rotation;
                float _CloudDriftSpeed;
                half4 _HorizonColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                float yaw = radians(_Rotation + _Time.y * _CloudDriftSpeed);
                float c = cos(yaw), s = sin(yaw);
                float3 rd = float3(d.x * c - d.z * s, d.y, d.x * s + d.z * c);

                float u = atan2(rd.x, rd.z) / (2.0 * PI) + 0.5;
                // Seamless horizontal mirror-wrap eliminates 0/1 panorama seam completely at all 360° angles!
                float uSeamless = 1.0 - abs(frac(u) * 2.0 - 1.0);
                // Map upper hemisphere [0..+1] cleanly onto our hand-painted horizon-to-zenith panorama!
                float elev = asin(clamp(rd.y, -1.0, 1.0)) / (0.5 * PI);
                float v = saturate(elev * 0.88 + 0.08);

                half3 sky = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(uSeamless, v)).rgb * _Tint.rgb * _Exposure;
                half belowMask = smoothstep(0.02h, -0.18h, (half)rd.y);
                sky = lerp(sky, _HorizonColor.rgb, belowMask);
                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
