Shader "Naruto/VerticalSlice/TriplanarAnimeCel"
{
    Properties
    {
        [MainTexture] _BaseMap("Triplanar Albedo Map", 2D) = "white" {}
        _BumpMap("Triplanar Normal Map", 2D) = "bump" {}
        [MainColor] _BaseColor("Base Color Tint", Color) = (1, 1, 1, 1)
        _TileScale("World Tiling Scale (1/m)", Float) = 0.25
        _BumpScale("Normal Strength", Range(0, 2)) = 0.85
        _BlendSharpness("Triplanar Blend Sharpness", Range(1, 12)) = 5.0
        [Toggle(_USE_UV_ALBEDO)] _UseUV("Use Mesh UV Instead of Triplanar", Float) = 0

        [Header(Genshin Anime Cel Lighting)]
        _ShadowColor("Shadow Tint (Warm Violet-Blue)", Color) = (0.58, 0.63, 0.78, 1)
        _DeepShadowColor("Deep Shadow Tint", Color) = (0.44, 0.48, 0.64, 1)
        _CelThreshold("Cel Step Threshold", Range(-0.4, 0.6)) = 0.06
        _CelSmooth("Cel Smoothness", Range(0.01, 0.25)) = 0.075
        _ShadowStrength("Cast Shadow Strength", Range(0, 1)) = 0.62
        _RimColor("Sun Rim Color", Color) = (1.0, 0.92, 0.76, 1)
        _RimIntensity("Rim Intensity", Range(0, 0.8)) = 0.14
        _TopMossColor("Top Ledge Moss Tint", Color) = (0.36, 0.56, 0.26, 1)
        _TopMossAmount("Top Ledge Moss Blend", Range(0, 1)) = 0.0

        [Header(Emissive Lanterns And Windows)]
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionStrength("Emission Strength", Range(0, 5)) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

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
            #pragma shader_feature_local _USE_UV_ALBEDO
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _TileScale;
                half _BumpScale;
                half _BlendSharpness;
                half4 _ShadowColor;
                half4 _DeepShadowColor;
                half _CelThreshold;
                half _CelSmooth;
                half _ShadowStrength;
                half4 _RimColor;
                half _RimIntensity;
                half4 _TopMossColor;
                half _TopMossAmount;
                half4 _EmissionColor;
                half _EmissionStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : COLOR;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color      = IN.color;
                OUT.fogFactor  = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half3 SampleTriplanarAlbedo(float3 posWS, half3 w)
            {
                float2 uvX = posWS.zy * _TileScale;
                float2 uvY = posWS.xz * _TileScale;
                float2 uvZ = posWS.xy * _TileScale;
                half3 cx = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb;
                half3 cy = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb;
                half3 cz = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb;
                return cx * w.x + cy * w.y + cz * w.z;
            }

            half3 SampleTriplanarNormal(float3 posWS, half3 nWS, half3 w)
            {
                float2 uvX = posWS.zy * _TileScale;
                float2 uvY = posWS.xz * _TileScale;
                float2 uvZ = posWS.xy * _TileScale;

                half3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                half3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                half3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);

                // Whiteout/UDN triplanar normal swizzle into World Space
                half3 nx = half3(0, tx.y, tx.x) + half3(nWS.x, 0, 0);
                half3 ny = half3(ty.x, 0, ty.y) + half3(0, nWS.y, 0);
                half3 nz = half3(tz.x, tz.y, 0) + half3(0, 0, nWS.z);

                return normalize(nWS + (nx * w.x + ny * w.y + nz * w.z - nWS) * saturate(_BumpScale));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 geomN = normalize(IN.normalWS);
                half3 triW = pow(abs(geomN) + 1e-4h, _BlendSharpness);
                triW /= max(dot(triW, half3(1, 1, 1)), 1e-4h);

                half3 texAlbedo;
                half3 N;
                #if defined(_USE_UV_ALBEDO)
                    texAlbedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                    N = geomN;
                #else
                    texAlbedo = SampleTriplanarAlbedo(IN.positionWS, triW);
                    N = SampleTriplanarNormal(IN.positionWS, geomN, triW);
                #endif

                // Subtle macro world-space variation so large stones/roofs/cliffs never look tiled or flat!
                float macroNoise = sin(IN.positionWS.x * 0.085 + IN.positionWS.z * 0.062) * cos(IN.positionWS.y * 0.11 - IN.positionWS.x * 0.045);
                half3 albedo = texAlbedo * _BaseColor.rgb * (0.95h + 0.07h * (half)macroNoise);

                // Optional top-ledge moss & crevice shading for cliffs & carved stonework
                if (_TopMossAmount > 0.01h)
                {
                    half upMask = smoothstep(0.56h, 0.84h, geomN.y) * saturate(0.55h + 0.45h * (half)macroNoise);
                    albedo = lerp(albedo, _TopMossColor.rgb * (0.85h + 0.30h * texAlbedo.g), upMask * _TopMossAmount);
                }

                // Soft contact darkening right at ground/socket crevices
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize(mainLight.direction);

                half ndl = dot(N, L);
                half geomNdl = dot(geomN, L);
                half hybridNdl = lerp(geomNdl, ndl, 0.72h);

                half shadowAtten = lerp(1.0h, mainLight.shadowAttenuation, _ShadowStrength);
                half litStep  = smoothstep(_CelThreshold - _CelSmooth, _CelThreshold + _CelSmooth, hybridNdl);
                half deepStep = smoothstep(_CelThreshold - 0.32h, _CelThreshold - 0.12h, hybridNdl);

                half cel = litStep * lerp(0.45h, 1.0h, shadowAtten);
                half3 shadowBand = lerp(_DeepShadowColor.rgb, _ShadowColor.rgb, deepStep);
                half3 sunBand = lerp(shadowBand, half3(1.04h, 1.00h, 0.93h), cel);

                // Warm sunlit ambient bounce (Genshin-style bright shadow clarity — never muddy black!)
                half3 skyBounce = SampleSH(N) * 0.42h;
                half3 litCol = albedo * (mainLight.color * sunBand + skyBounce);

                // Additional warm point lights (Ichiraku Ramen & street lanterns!)
                #ifdef _ADDITIONAL_LIGHTS
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light addL = GetAdditionalLight(li, IN.positionWS);
                        half addNdl = saturate(dot(N, addL.direction) * 0.5h + 0.5h);
                        litCol += albedo * addL.color * (addL.distanceAttenuation * addNdl * 0.85h);
                    }
                #endif

                // Subtle golden rim along sunlit roof ridges and carved Hokage brows
                half rim = pow(1.0h - saturate(dot(geomN, V)), 3.5h) * _RimIntensity * saturate(geomNdl + 0.35h) * shadowAtten;
                litCol += _RimColor.rgb * rim;

                // Emissive warm paper lanterns & glowing shoji windows
                litCol += _EmissionColor.rgb * _EmissionStrength;

                // Crisp anime aerial haze blending toward sunlit horizon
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
