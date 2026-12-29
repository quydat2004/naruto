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

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half _WaveSpeed;
                half _WaveScale;
            CBUFFER_END
            float4 _PlayerWorldPos;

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
                half glint = smoothstep(0.982h, 0.999h, dot(N, SafeNormalize(sun.direction + V)));
                half depthTint = saturate(0.32h + 0.16h * swell + 0.085h * crossWave + 0.4h * grazing);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, depthTint);
                water *= lerp(half3(0.35h,0.49h,0.64h), half3(1,1,1), shade);
                water += half3(0.22h,0.34h,0.43h) * grazing * grazing * (0.2h + 0.8h * shade);

                float3 delta = IN.positionWS - _PlayerWorldPos.xyz;
                float radius = length(delta.xz);
                half contact = saturate(_PlayerWorldPos.w * 0.32) * saturate(1.0 - abs(delta.y) * 1.8);
                float ring = abs(frac(radius * 1.6 - _Time.y * 1.9 + 0.045 * crossWave) - 0.5);
                half wake = contact * (1.0 - smoothstep(0.025, 0.095, ring)) * saturate(1.55 - radius);
                half highlights = crest * (0.02h + 0.76h * fleck + glint * fleck) * shade + 0.72h * wake;
                half3 finalCol = MixFog(water + _FoamColor.rgb * highlights, IN.fogFactor);
                return half4(finalCol, lerp(_DeepColor.a, _ShallowColor.a, depthTint));
            }
            ENDHLSL
        }
    }
}
