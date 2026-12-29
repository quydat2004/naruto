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
            #include "../../Rendering/Shaders/VillageAtmosphere.hlsl"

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
                half clear = 1 - saturate(_VillageWeather.y * .86h + _VillageWeather.z * .24h);
                half cloud = smoothstep(.21h,.58h,dot(sky,half3(.3h,.58h,.12h)));
                half3 blue = lerp(half3(.32h,.65h,.91h),half3(.035h,.24h,.63h),smoothstep(.07,.72,d.y));
                sky = lerp(sky,blue,(1-cloud)*clear*.61h);
                sky = lerp(unity_FogColor.rgb * (.62h + sky * .53h), sky, clear);
                float sunAngle = saturate(dot(d,_MainLightPosition.xyz));
                half disc = smoothstep(.99974,.99983,sunAngle);
                half bloom = exp2((sunAngle-1)*46);
                sky += half3(1,.81h,.5h)*clear*(disc*4.0h + bloom*.46h + bloom*bloom*.54h);
                // The mountain silhouettes stay on the compass while the clouds drift.
                float2 horizon = d.xz / max(.001,length(d.xz));
                float2 folds = sin(horizon * float2(14,19) + horizon.yx * 7);
                float rock = SAMPLE_TEXTURE2D_LOD(_VillageNoise,sampler_VillageNoise,horizon*2.73,0).r-.5;
                float spurs = SAMPLE_TEXTURE2D_LOD(_VillageNoise,sampler_VillageNoise,horizon*7.61,0).r-.5;
                float farPeak = .151 + .049*folds.x+.027*folds.y+.144*rock+.045*spurs;
                float nearPeak = .075-.035*folds.x+.028*folds.y-.062*rock+.097*spurs;
                half3 mist = lerp(_HorizonColor.rgb,unity_FogColor.rgb,.78h+.22h*_VillageWeather.y);
                sky = lerp(mist,sky,smoothstep(.02,.30,d.y));
                sky *= lerp(half3(1,1,1),half3(.77h,.99h,1.09h),smoothstep(.14,.6,d.y));
                half3 ridge = mist * half3(.48h,.63h,.84h);
                half3 farColor = lerp(mist,ridge,smoothstep(.015,.25,d.y)*(.81h + .25h*rock));
                sky = lerp(farColor,sky,smoothstep(farPeak-.003,farPeak+.003,d.y));
                half3 nearColor = lerp(mist,ridge*half3(.64h,.79h,.87h),smoothstep(-.06,.13,d.y)*(.88h+.16h*spurs));
                sky = lerp(nearColor,sky,smoothstep(nearPeak-.002,nearPeak+.002,d.y));
                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
