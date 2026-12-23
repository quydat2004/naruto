Shader "Naruto/AnimeCel"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Tint", Color) = (1, 1, 1, 1)
        _ILMMap("ILM Map (R:Metal G:AO B:Spec/Sheen A:Outline)", 2D) = "gray" {}
        _FaceSDFMap("Face Shadow SDF Map", 2D) = "gray" {}

        [Header(Cel Shading)]
        _ShadowColor("Shadow Tint", Color) = (0.76, 0.67, 0.78, 1)
        _DeepShadowColor("Deep Shadow Tint", Color) = (0.60, 0.50, 0.65, 1)
        _ShadowThreshold("Cel Step Threshold", Range(-0.5, 0.8)) = 0.08
        _ShadowSmooth("Cel Step Smoothness", Range(0.005, 0.25)) = 0.045
        _ShadowStrength("Cast Shadow Blend", Range(0, 1)) = 0.85

        [Header(Face SDF)]
        [Toggle(_FACE_SDF_ON)] _IsFace("Use Face Shadow SDF", Float) = 0
        _FaceForward("Head Forward WS (Set by Script)", Vector) = (0, 0, 1, 0)
        _FaceRight("Head Right WS (Set by Script)", Vector) = (1, 0, 0, 0)
        _FaceSDFSmooth("Face SDF Softness", Range(0.005, 0.2)) = 0.04

        [Header(Hair And Specular)]
        [Toggle(_HAIR_SHEEN_ON)] _IsHair("Enable Hair Angel Ring", Float) = 0
        _SpecColor("Specular / Sheen Color", Color) = (1.0, 0.95, 0.84, 1)
        _SpecPower("Specular Tightness", Range(4, 128)) = 32
        _SpecIntensity("Specular Intensity", Range(0, 2)) = 0.55
        _HairSheenIntensity("Hair Sheen Intensity", Range(0, 1.5)) = 0.42

        [Header(Rim Light)]
        _RimColor("Rim Color", Color) = (1.0, 0.94, 0.86, 1)
        _RimThreshold("Rim Threshold", Range(0.1, 0.95)) = 0.64
        _RimSmooth("Rim Smoothness", Range(0.02, 0.4)) = 0.18
        _RimIntensity("Rim Intensity", Range(0, 1.5)) = 0.28

        [Header(Outline)]
        _OutlineColor("Outline Tint", Color) = (0.24, 0.16, 0.22, 1)
        _OutlineWidth("Outline Width (mm)", Range(0, 5)) = 1.65
        [Toggle(_USE_BAKED_OUTLINE_NORMALS)] _UseBakedNormals("Use Smoothed Normals (VertexColor)", Float) = 1

        [Header(Chakra Glow)]
        _GlowColor("Chakra Glow Color", Color) = (1.0, 0.55, 0.15, 1)
        _GlowIntensity("Chakra Glow Intensity", Range(0, 3)) = 0

        [Header(Culling)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Face Cull", Float) = 2
        [Enum(UnityEngine.Rendering.CullMode)] _ShadowCull("Shadow Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ILMMap);     SAMPLER(sampler_ILMMap);
        TEXTURE2D(_FaceSDFMap); SAMPLER(sampler_FaceSDFMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadowColor;
            half4 _DeepShadowColor;
            half _ShadowThreshold;
            half _ShadowSmooth;
            half _ShadowStrength;
            half _IsFace;
            float4 _FaceForward;
            float4 _FaceRight;
            half _FaceSDFSmooth;
            half _IsHair;
            half4 _SpecColor;
            half _SpecPower;
            half _SpecIntensity;
            half _HairSheenIntensity;
            half4 _RimColor;
            half _RimThreshold;
            half _RimSmooth;
            half _RimIntensity;
            half4 _OutlineColor;
            half _OutlineWidth;
            half _UseBakedNormals;
            half4 _GlowColor;
            half _GlowIntensity;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            half4  color      : COLOR; // RGB = Smoothed Outline Normal in Object Space (0..1 -> -1..1), A = Outline Width Mask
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

        Varyings BaseVert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.color = input.color;
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        // Pass 1: Smoothed Inverted-Hull Anime Outline
        Pass
        {
            Name "Contour"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            #pragma multi_compile _ _LEAF_OUTLINE_OFF
            #pragma shader_feature_local _USE_BAKED_OUTLINE_NORMALS

            Varyings OutlineVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                #if defined(_LEAF_OUTLINE_OFF)
                    output.positionCS = float4(0, 0, 0, 0);
                    output.positionWS = 0;
                    output.normalWS = half3(0, 1, 0);
                    output.uv = input.uv;
                    output.color = input.color;
                    output.fogFactor = 0;
                    return output;
                #endif

                if (_OutlineWidth < 0.01h)
                {
                    output.positionCS = float4(0, 0, 0, 0);
                    output.positionWS = 0;
                    output.normalWS = half3(0, 1, 0);
                    output.uv = input.uv;
                    output.color = input.color;
                    output.fogFactor = 0;
                    return output;
                }

                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                float4 clipPos = TransformWorldToHClip(worldPos);

                float3 smoothNormalOS = input.normalOS;
                #if defined(_USE_BAKED_OUTLINE_NORMALS)
                    float3 decoded = input.color.rgb * 2.0 - 1.0;
                    if (dot(decoded, decoded) > 0.1)
                        smoothNormalOS = normalize(decoded);
                #endif

                float3 normalWS = normalize(TransformObjectToWorldNormal(smoothNormalOS));
                half widthMask = input.color.a;
                float distScale = clamp(clipPos.w * 0.42, 0.55, 2.4);
                float extrude = 0.001 * _OutlineWidth * widthMask * distScale;

                worldPos += normalWS * extrude;
                clipPos = TransformWorldToHClip(worldPos);

                // Subtle depth bias so outline never Z-fights with front surface
                #if UNITY_REVERSED_Z
                    clipPos.z -= 0.000035;
                #else
                    clipPos.z += 0.000035;
                #endif

                output.positionWS = worldPos;
                output.positionCS = clipPos;
                output.normalWS = normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(clipPos.z);
                return output;
            }

            half4 OutlineFrag(Varyings input) : SV_Target
            {
                clip(input.color.a - 0.08h);
                half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 inkCol = baseCol * baseCol * 0.42h + _OutlineColor.rgb * baseCol * 0.65h;
                return half4(MixFog(inkCol, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        // Pass 2: Main Anime Cel Shading Forward Pass
        Pass
        {
            Name "AnimeCelForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex BaseVert
            #pragma fragment CelFrag
            #pragma shader_feature_local _FACE_SDF_ON
            #pragma shader_feature_local _HAIR_SHEEN_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            half4 CelFrag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(input.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half4 ilm = SAMPLE_TEXTURE2D(_ILMMap, sampler_ILMMap, input.uv);

                half metalMask = ilm.r;
                half aoMask = ilm.g;
                half specMask = ilm.b;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lightDir = normalize(mainLight.direction);
                half shadowAtten = lerp(1.0h, mainLight.shadowAttenuation, _ShadowStrength);

                half litFactor = 1.0h;
                half deepFactor = 1.0h;

                #if defined(_FACE_SDF_ON)
                    // Genshin-style Face Shadow SDF: sweeps cleanly across anime face without nose/cheek polygon artifacts
                    float3 headFwd = normalize(float3(_FaceForward.x, 0.0, _FaceForward.z) + float3(0, 0, 1e-5));
                    float3 headRight = normalize(float3(_FaceRight.x, 0.0, _FaceRight.z) + float3(1e-5, 0, 0));
                    float3 lightXZ = normalize(float3(lightDir.x, 0.0, lightDir.z) + float3(0, 0, 1e-5));

                    float fDotL = dot(headFwd, lightXZ);
                    float rDotL = dot(headRight, lightXZ);

                    float2 sdfUV = input.uv;
                    // Mirror SDF map horizontally when light comes from left side
                    if (rDotL < 0.0)
                        sdfUV.x = 1.0 - sdfUV.x;

                    half sdfThreshold = SAMPLE_TEXTURE2D(_FaceSDFMap, sampler_FaceSDFMap, sdfUV).r;
                    // Map fDotL from [-1..1] -> [0..1] lighting progression
                    half lightProg = saturate(fDotL * 0.5 + 0.5);
                    half sdfLit = smoothstep(sdfThreshold - _FaceSDFSmooth, sdfThreshold + _FaceSDFSmooth, lightProg);
                    // Eye & iris atlas region (v < 0.28) stays clean luminous anime white/sapphire (Genshin trick!)
                    if (input.uv.y < 0.28h)
                    {
                        litFactor = lerp(0.82h, 1.0h, shadowAtten);
                        deepFactor = 1.0h;
                    }
                    else
                    {
                        litFactor = sdfLit * lerp(0.55h, 1.0h, shadowAtten);
                        deepFactor = smoothstep(0.05h, 0.45h, litFactor);
                    }
                #else
                    half ndotl = dot(n, lightDir);
                    half halfLambert = ndotl * 0.5h + 0.5h;
                    // Permanent AO pushes crevices smoothly into shadow
                    half celCoord = (halfLambert * lerp(0.55h, 1.0h, aoMask)) * lerp(0.35h, 1.0h, shadowAtten);
                    half thresh = _ShadowThreshold * 0.5h + 0.45h;
                    litFactor = smoothstep(thresh - _ShadowSmooth, thresh + _ShadowSmooth, celCoord);
                    deepFactor = smoothstep(thresh - 0.24h, thresh - 0.12h, celCoord);
                #endif

                half3 shadowTint = lerp(_DeepShadowColor.rgb, _ShadowColor.rgb, deepFactor);
                half3 lightTint = lerp(shadowTint, half3(1.02h, 1.00h, 0.98h), litFactor);
                half3 envSun = lerp(half3(1.0h, 1.0h, 1.0h), clamp(mainLight.color, 0.35h, 1.25h), 0.45h);
                half3 rgb = albedo * lightTint * envSun;

                // Stylized Specular & Metal Highlight (Headband steel, kunai, zipper)
                half3 halfVec = SafeNormalize(lightDir + viewDir);
                half ndoth = saturate(dot(n, halfVec));
                half specStep = smoothstep(0.82h, 0.92h, pow(ndoth, max(4.0h, _SpecPower * lerp(0.5h, 1.5h, metalMask))));
                rgb += specStep * _SpecColor.rgb * (_SpecIntensity * (metalMask * 1.4h + specMask * 0.35h)) * litFactor;

                // Genshin-style Hair Angel-Ring Sheen
                #if defined(_HAIR_SHEEN_ON)
                    half viewLift = saturate(1.0h - abs(dot(n, viewDir) - 0.55h) * 2.2h);
                    half sheenBand = specMask * smoothstep(0.45h, 0.78h, ndoth) * viewLift;
                    rgb += sheenBand * _SpecColor.rgb * _HairSheenIntensity * lerp(0.35h, 1.0h, litFactor);
                #endif

                // Subtle Anime Rim Light on sunlit silhouette edge
                half fresnel = 1.0h - saturate(dot(n, viewDir));
                half rim = smoothstep(_RimThreshold, _RimThreshold + _RimSmooth, fresnel) * saturate(dot(n, lightDir) + 0.45h) * shadowAtten;
                #if defined(_FACE_SDF_ON)
                    rim *= 0.35h; // Keep face rim gentle
                #endif
                rgb += rim * _RimColor.rgb * _RimIntensity;

                // Chakra / Technique Glow (Sage / Kurama / Rasengan feedback)
                rgb += _GlowColor.rgb * _GlowIntensity * (albedo * 0.45h + 0.15h);

                return half4(MixFog(rgb, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        // Pass 3: One-Sided Shadow Caster by default (Two-Sided overridden by Renderer only on hair/thin cloth)
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull [_ShadowCull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            float3 _LightDirection;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE * posCS.w);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE * posCS.w);
                #endif
                return posCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        // Pass 4: DepthOnly
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BaseVert
            #pragma fragment DepthFrag

            half4 DepthFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    // Built-in fallback preview
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            Cull [_Cull]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _BaseMap;
            float4 _BaseColor;
            struct v { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            v vert(appdata_full a)
            {
                v o;
                o.pos = UnityObjectToClipPos(a.vertex);
                o.uv = a.texcoord;
                o.n = UnityObjectToWorldNormal(a.normal);
                return o;
            }
            float4 frag(v i) : SV_Target
            {
                float3 c = tex2D(_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float lit = smoothstep(0.05, 0.15, dot(normalize(i.n), normalize(float3(-0.4, 0.7, -0.55))));
                return float4(c * lerp(0.72, 1.0, lit), 1.0);
            }
            ENDCG
        }
    }
}
