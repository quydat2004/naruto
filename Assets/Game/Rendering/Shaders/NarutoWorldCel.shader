Shader "Naruto/WorldCel"
{
    Properties
    {
        _Tint ("Global Tint", Color) = (1, 1, 1, 1)
        _ShadowColor ("Cel Shadow Tint", Color) = (0.56, 0.62, 0.80, 1)
        _CelThreshold ("Cel Threshold", Range(-0.3, 0.5)) = 0.08
        _CelSmooth ("Cel Smoothness", Range(0.01, 0.25)) = 0.05
        _RimIntensity ("Subtle Rim", Range(0, 0.5)) = 0.24
        _WindStrength ("Foliage Wind Strength", Range(0, 0.5)) = 0.0
        _OutlineWidth ("Anime Ink Width (mm)", Range(0, 3.0)) = 0.95
        _OutlineColor ("Anime Ink Tint", Color) = (0.20, 0.14, 0.20, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        // Pass 1: Delicate Distance-Compensated Anime Ink Contour (matches Naruto V7 art style!)
        Pass
        {
            Name "Contour"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _LEAF_OUTLINE_OFF

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VillageAtmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _ShadowColor;
                half _CelThreshold;
                half _CelSmooth;
                half _RimIntensity;
                half _WindStrength;
                half _OutlineWidth;
                half4 _OutlineColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4  color      : COLOR;
                half   fogFactor  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings OutlineVert(Attributes IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                Varyings OUT;
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                #if defined(_LEAF_OUTLINE_OFF)
                    OUT.positionCS = float4(0, 0, 0, 0);
                    OUT.positionWS = 0;
                    OUT.color = IN.color;
                    OUT.fogFactor = 0;
                    return OUT;
                #endif

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float4 clipPos = TransformWorldToHClip(posWS);
                // Fade out smoothly beyond 32m so distant villagers never blob into thick black silhouettes
                float distFade = 1.0 - smoothstep(18.0, 34.0, clipPos.w);
                if (_OutlineWidth < 0.01h || _WindStrength > 0.001h || distFade <= 0.01)
                {
                    OUT.positionCS = float4(0, 0, 0, 0);
                    OUT.positionWS = posWS;
                    OUT.color = IN.color;
                    OUT.fogFactor = 0;
                    return OUT;
                }

                float3 nWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float distScale = clamp(clipPos.w * 0.28, 0.35, 1.35) * distFade;
                posWS += nWS * (0.001 * _OutlineWidth * distScale);
                clipPos = TransformWorldToHClip(posWS);
                #if UNITY_REVERSED_Z
                    clipPos.z -= 0.000028;
                #else
                    clipPos.z += 0.000028;
                #endif

                OUT.positionWS = posWS;
                OUT.positionCS = clipPos;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(clipPos.z);
                return OUT;
            }

            half4 OutlineFrag(Varyings IN) : SV_Target
            {
                half3 baseCol = IN.color.rgb * _Tint.rgb;
                half3 inkCol = lerp(baseCol * _OutlineColor.rgb * 0.78h, _OutlineColor.rgb, 0.45h);
                return half4(VillageAir(inkCol, IN.positionWS, IN.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        // Pass 2: Genshin-Style Luminous 2-Tier Anime Cel + Warm SSS Terminator + Sunlit Rim
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "VillageAtmosphere.hlsl"

            float4 _PlayerWorldPos;

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _ShadowColor;
                half _CelThreshold;
                half _CelSmooth;
                half _RimIntensity;
                half _WindStrength;
                half _OutlineWidth;
                half4 _OutlineColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : COLOR;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                if (_WindStrength > 0.001)
                {
                    float sway = sin(_Time.y * 2.25 + posWS.x * 0.22 + posWS.z * 0.19) * _WindStrength
                               + cos(_Time.y * 4.10 + posWS.z * 0.45) * (_WindStrength * 0.25);
                    float hMask = saturate(frac(posWS.y * 0.12));
                    posWS.x += sway * hMask;
                    posWS.z += sway * 0.65 * hMask;

                    float3 fromPlayer = posWS - _PlayerWorldPos.xyz;
                    float horizDist = length(fromPlayer.xz);
                    if (horizDist < 1.85 && abs(fromPlayer.y) < 2.2)
                    {
                        float push = (1.0 - horizDist / 1.85) * saturate(0.35 + _PlayerWorldPos.w * 0.12) * 0.48 * hMask;
                        float2 dirXZ = horizDist > 0.001 ? (fromPlayer.xz / horizDist) : float2(1.0, 0.0);
                        posWS.xz += dirXZ * push;
                        posWS.y -= push * 0.22;
                    }
                }

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color      = IN.color;
                OUT.fogFactor  = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 N = normalize(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize(mainLight.direction);

                half ndl = dot(N, L);
                half shadowFade = GetMainLightShadowFade(IN.positionWS);
                half realShadow = lerp(mainLight.shadowAttenuation, 1.0h, shadowFade);
                half shadowAtten = lerp(0.46h, 1.0h, realShadow);

                half litStep = smoothstep(_CelThreshold - _CelSmooth, _CelThreshold + _CelSmooth, ndl);
                half midStep = smoothstep(_CelThreshold - 0.30h, _CelThreshold - 0.08h, ndl);
                half cel = litStep * shadowAtten;

                half3 albedo = IN.color.rgb * _Tint.rgb;
                half3 deepShadow = _ShadowColor.rgb * half3(0.76h, 0.74h, 0.84h);
                half3 shadowBand = lerp(deepShadow, _ShadowColor.rgb, midStep);
                half3 sunBand = lerp(shadowBand, half3(1.05h, 1.01h, 0.94h), cel);

                // Warm Genshin SSS terminator along cel boundary (makes villager faces & fabrics feel alive!)
                half sssBand = litStep * (1.0h - litStep) * 4.0h * shadowAtten;
                sunBand += half3(0.18h, 0.07h, 0.03h) * sssBand * 0.45h;

                half cover = VillageCloud(IN.positionWS, L);
                half3 sunColor = clamp(mainLight.color, 0.35h, 1.25h) * VillageSun(cover * cel * 0.62h);
                half3 ambient = SampleSH(N) * 0.24h;
                half3 litCol = albedo * (sunColor * sunBand + ambient);

                // Delicate sunlit Fresnel rim + soft cool skylight edge in shadow (matches NarutoAnimeCel!)
                half fresnel = 1.0h - saturate(dot(N, V));
                half rim = smoothstep(0.56h, 0.82h, fresnel) * _RimIntensity * saturate(ndl + 0.42h) * shadowAtten;
                litCol += half3(1.0h, 0.93h, 0.80h) * rim * (0.40h + 0.60h * albedo);
                half skyEdge = fresnel * fresnel * saturate(N.y * 0.65h + 0.50h);
                litCol += half3(0.06h, 0.085h, 0.13h) * skyEdge * (1.0h - 0.65h * cel);
                // Soft warm ground bounce lifting underside of arms/hem
                litCol += albedo * half3(0.11h, 0.07h, 0.04h) * saturate(-N.y);

                litCol = VillageAir(litCol, IN.positionWS, IN.fogFactor);
                return half4(litCol, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
