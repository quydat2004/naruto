Shader "Naruto/WorldCel"
{
    Properties
    {
        _Tint ("Global Tint", Color) = (1, 1, 1, 1)
        _ShadowColor ("Cel Shadow Tint", Color) = (0.62, 0.70, 0.86, 1)
        _CelThreshold ("Cel Threshold", Range(-0.3, 0.5)) = 0.08
        _CelSmooth ("Cel Smoothness", Range(0.01, 0.25)) = 0.06
        _RimIntensity ("Subtle Rim", Range(0, 0.5)) = 0.14
        _WindStrength ("Foliage Wind Strength", Range(0, 0.5)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Global character world position (xyz = pos, w = speed) for living foliage brush-through!
            float4 _PlayerWorldPos;

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _ShadowColor;
                half _CelThreshold;
                half _CelSmooth;
                half _RimIntensity;
                half _WindStrength;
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
                half4  color      : TEXCOORD2;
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

                    // Living brush-through reaction as player runs past bushes/grass!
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
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize(mainLight.direction);

                half ndl = dot(N, L);
                half litStep = smoothstep(_CelThreshold - _CelSmooth, _CelThreshold + _CelSmooth, ndl);
                half midStep = smoothstep(_CelThreshold - 0.26h, _CelThreshold - 0.10h, ndl);
                half shadowAtten = lerp(0.56h, 1.0h, mainLight.shadowAttenuation);
                half cel = lerp(midStep * 0.48h, 1.0h, litStep) * shadowAtten;

                half3 albedo = IN.color.rgb * _Tint.rgb;
                half3 ambient = SampleSH(N) * 0.36h;
                half3 sunBand = lerp(_ShadowColor.rgb, half3(1.00h, 0.98h, 0.94h), cel);
                half3 litCol = albedo * (mainLight.color * sunBand + ambient);

                half rim = pow(1.0h - saturate(dot(N, V)), 3.4h) * _RimIntensity * saturate(ndl + 0.30h);
                litCol += mainLight.color * rim;

                // Warm sunlit anime roll-off so bright Konoha stone roads stay rich sandstone-cream & luminous VFX POP!
                half roadBright = saturate((dot(albedo, half3(0.33h, 0.34h, 0.33h)) - 0.72h) * 4.0h);
                litCol *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.84h, 0.81h, 0.75h), roadBright);
                litCol = litCol / (1.0h + max(half3(0,0,0), litCol - 0.80h) * 0.62h);

                litCol = MixFog(litCol, IN.fogFactor);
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
    }
}
