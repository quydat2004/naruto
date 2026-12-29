Shader "Naruto/WaterStylized"
{
    Properties
    {
        _ShallowColor ("Shallow Anime Cyan", Color) = (0.20, 0.72, 0.86, 0.88)
        _DeepColor ("Deep Ocean Blue", Color) = (0.08, 0.32, 0.56, 0.94)
        _FoamColor ("Sparkle Foam", Color) = (0.90, 0.98, 1.00, 1.0)
        _WaveSpeed ("Wave Speed", Range(0.1, 4.0)) = 1.25
        _WaveScale ("Wave Scale", Range(0.02, 1.0)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "StylizedWater"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "VillageAtmosphere.hlsl"
            float _VillageWaterDepth;

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half _WaveSpeed;
                half _WaveScale;
            CBUFFER_END
            float4 _PlayerWorldPos;
            float4 _ShinobiRippleA, _ShinobiRippleB;

            half FootWave(float2 pos, float4 stepData)
            {
                float age = saturate((_Time.y - stepData.z) / .56);
                float ring = length(pos - stepData.xy) - (.08 + age * (.96 - .22 * age));
                half front = 1.0 - smoothstep(.014, .065, abs(ring));
                half tail = 1.0 - smoothstep(.008, .044, abs(ring + .145));
                return (front + .38h * tail) * stepData.w * (1.0 - age) * (1.0 - age);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float w = sin(posWS.x * _WaveScale + _Time.y * _WaveSpeed) * cos(posWS.z * _WaveScale * 0.9 - _Time.y * _WaveSpeed * 0.8);
                posWS.y += w * 0.08;
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz * (_WaveScale * 7.0);
                float t = _Time.y * _WaveSpeed;
                float swell = sin(p.x * 0.49 + t + cos(p.y * 0.72 - t * 0.35));
                float crossWave = sin(p.y * 1.7 - t + swell * 1.25);
                float phase = p.x * 9.2 - t * 2.3 + 1.8 * swell + sin(p.y * 3.8 + t) + 1.1 * crossWave;
                float ripple = sin(phase);
                float breakup = sin(p.x * 5.5 + p.y * 2.2 + t + crossWave * 3.5);
                float aa = max(fwidth(phase), 0.02);
                half detail = 1.0h - smoothstep(0.5, 2.2, aa);
                half crest = (1.0h - smoothstep(0.045, 0.14 + aa * 0.38, abs(ripple))) * detail;
                half fleck = smoothstep(0.66, 0.99, breakup) * smoothstep(-0.4, 0.85, crossWave);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half3 N = normalize(half3(0.058 * swell, 1, 0.066 * crossWave + 0.032 * ripple * detail));
                half grazing = 1.0h - saturate(abs(dot(V, N)));
                Light sun = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half shade = lerp(1.0h, sun.shadowAttenuation, 1.0h - GetMainLightShadowFade(IN.positionWS));
                half glint = smoothstep(0.974h, 0.996h, dot(N, SafeNormalize(sun.direction + V)));
                // Genshin-style sparkling diamond sun flecks twinkling on sunlit ripples!
                float spA = sin(p.x * 16.5 + t * 2.9 + crossWave * 2.4) * cos(p.y * 15.2 - t * 2.2 + swell * 2.1);
                half diamondSparkle = smoothstep(0.89h, 0.99h, (half)spA) * detail * shade * saturate(grazing * 1.4h + 0.35h);

                half depthTint = saturate(0.32h + 0.16h * swell + 0.085h * crossWave + 0.4h * grazing);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, depthTint);
                half foam = 0;
                half caustics = 0;
                UNITY_BRANCH if (_VillageWaterDepth > .5)
                {
                    float scene = SampleSceneDepth(GetNormalizedScreenSpaceUV(IN.positionCS));
                    float depth = LinearEyeDepth(scene, _ZBufferParams) - IN.positionCS.w;
                    depth = depth < -.01 ? 100.0 : max(depth,0.0);
                    float thickness = depth * max(.14h, abs(V.y));
                    half shoal = 1 - smoothstep(.07,1.85,thickness);
                    water = lerp(water,_ShallowColor.rgb * half3(.82h,1.24h,1.08h),.68h*shoal);

                    // Animated dancing Fontaine/Liyue underwater caustic web in shallow canal water & around pillars!
                    float2 cUv1 = IN.positionWS.xz * 0.62 + float2(t * 0.18, -t * 0.14);
                    float2 cUv2 = IN.positionWS.xz * 0.85 + float2(-t * 0.15, t * 0.21);
                    half cn1 = SAMPLE_TEXTURE2D(_VillageNoise, sampler_VillageNoise, cUv1).r;
                    half cn2 = SAMPLE_TEXTURE2D(_VillageNoise, sampler_VillageNoise, cUv2).r;
                    half web = 1.0h - smoothstep(0.02h, 0.14h, abs(cn1 - cn2));
                    caustics = web * shoal * (0.38h + 0.62h * shade) * 0.34h;

                    float edge = thickness + .048 * crossWave + .022 * ripple;
                    foam = (1 - smoothstep(.028,.125,edge)) * (.60h + .34h * breakup);
                    foam += (1 - smoothstep(.01,.048,abs(edge-.20))) * fleck * .64h;
                }
                water *= VillageSun(VillageCloud(IN.positionWS,sun.direction));
                water *= lerp(half3(0.36h,0.50h,0.66h), half3(1,1,1), shade);
                water += half3(0.45h,0.92h,0.96h) * caustics;
                water += half3(0.24h,0.36h,0.46h) * grazing * grazing * (0.2h + 0.8h * shade);

                float2 surface = IN.positionWS.xz + float2(swell,crossWave)*.016;
                half wake = max(FootWave(surface, _ShinobiRippleA), FootWave(surface, _ShinobiRippleB));
                half fresnel = grazing * grazing * grazing;
                half3 reflectedSky = lerp(half3(.20h,.44h,.68h), unity_FogColor.rgb * half3(1.04h,1.02h,0.98h), grazing);
                water = lerp(water, reflectedSky, (.09h + .48h*fresnel) * (.25h + .75h*shade));
                half highlights = crest * (0.03h + 0.78h * fleck + glint * (0.45h + 0.75h * fleck)) * shade
                                + diamondSparkle * 0.52h + 0.75h * wake;
                half3 finalCol = VillageAir(water + _FoamColor.rgb * (highlights + foam), IN.positionWS, IN.fogFactor);
                return half4(finalCol, lerp(_DeepColor.a, _ShallowColor.a, depthTint));
            }
            ENDHLSL
        }
    }
}
