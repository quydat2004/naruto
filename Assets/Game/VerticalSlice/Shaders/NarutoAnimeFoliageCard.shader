Shader "Naruto/VerticalSlice/AnimeFoliageCard"
{
    Properties
    {
        [MainTexture] _BaseMap("Foliage Leaf Cluster (RGBA)", 2D) = "white" {}
        [MainColor] _BaseColor("Leaf Tint", Color) = (1, 1, 1, 1)
        _ShadowTint("Foliage Shadow Tint", Color) = (0.34, 0.52, 0.48, 1)
        _SubsurfaceColor("Backlit Sunlit Leaf Glow", Color) = (0.86, 0.98, 0.40, 1)
        _Cutoff("Alpha Clip Cutoff", Range(0.05, 0.85)) = 0.38
        _WindStrength("Gentle Wind Sway", Range(0, 0.5)) = 0.14
        _WindSpeed("Wind Speed", Range(0.2, 4.0)) = 1.65
        _SubsurfaceIntensity("Sun Translucency", Range(0, 1.0)) = 0.42
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }

        Pass
        {
            Name "FoliageForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Rendering/Shaders/VillageAtmosphere.hlsl"

            float4 _PlayerWorldPos;

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowTint;
                half4 _SubsurfaceColor;
                half _Cutoff;
                half _WindStrength;
                half _WindSpeed;
                half _SubsurfaceIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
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
                    float phase = posWS.x * 0.35 + posWS.z * 0.27 + posWS.y * 0.18;
                    float sway = sin(_Time.y * _WindSpeed + phase) * _WindStrength
                               + cos(_Time.y * (_WindSpeed * 1.9) + phase * 1.6) * (_WindStrength * 0.28);
                    float edgeWeight = saturate(IN.uv.y * 0.7 + 0.3);
                    posWS.x += sway * edgeWeight;
                    posWS.z += sway * 0.65 * edgeWeight;

                    float3 fromP = posWS - _PlayerWorldPos.xyz;
                    float hDist = length(fromP.xz);
                    if (hDist < 1.75 && abs(fromP.y) < 1.8)
                    {
                        float push = (1.0 - hDist / 1.75) * saturate(0.35 + _PlayerWorldPos.w * 0.10) * 0.42;
                        float2 dir = hDist > 0.001 ? (fromP.xz / hDist) : float2(1, 0);
                        posWS.xz += dir * push;
                    }
                }

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor  = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                // Screen-space derivative alpha sharpening -> razor-crisp leaf silhouettes!
                half sharpAlpha = (tex.a - _Cutoff) / max(fwidth(tex.a), 0.001h) + 0.5h;
                clip(sharpAlpha - 0.5h);

                half3 N = normalize(IN.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 canopyN = normalize(lerp(N, half3(0, 1, 0), 0.46h));
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half3 L = normalize(mainLight.direction);

                half ndl = dot(canopyN, L) * 0.5h + 0.5h;
                half cel = smoothstep(0.32h, 0.54h, ndl) * lerp(0.36h, 1.0h, mainLight.shadowAttenuation);

                float tintVar = 0.94 + 0.12 * sin(IN.positionWS.x * 0.13 + IN.positionWS.z * 0.17);
                half3 albedo = tex.rgb * _BaseColor.rgb * (half)tintVar;
                half3 sunBand = lerp(_ShadowTint.rgb, half3(1.08h, 1.03h, 0.90h), cel);
                half3 litCol = albedo * (mainLight.color * sunBand + SampleSH(canopyN) * 0.28h);

                // Sunlit translucent leaf rim glow + upper canopy crown warmth
                half backLit = pow(saturate(dot(-L, V)), 2.8h) * _SubsurfaceIntensity;
                half crownGlow = smoothstep(0.42h, 0.95h, IN.uv.y) * 0.16h * cel;
                litCol += _SubsurfaceColor.rgb * (backLit + crownGlow) * albedo;

                litCol = VillageAir(litCol, IN.positionWS, IN.fogFactor);
                return half4(litCol, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowTint;
                half4 _SubsurfaceColor;
                half _Cutoff;
                half _WindStrength;
                half _WindSpeed;
                half _SubsurfaceIntensity;
            CBUFFER_END

            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
