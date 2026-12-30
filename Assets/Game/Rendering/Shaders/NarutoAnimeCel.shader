Shader "Naruto/AnimeCel"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Tint", Color) = (1, 1, 1, 1)
        _ILMMap("ILM Map (R:Metal G:AO B:Spec/Sheen A:Outline)", 2D) = "gray" {}
        _FaceSDFMap("Face Shadow SDF Map", 2D) = "gray" {}

        [Header(Detail Normal Map)]
        [Toggle(_NORMALMAP_ON)] _UseNormalMap("Enable Detail Normal Map", Float) = 0
        [Normal] _BumpMap("Detail Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 0.80
        _ZipperBias("V2 zipper depth bias (mm)", Range(0, 6)) = 0

        [Header(Cel Shading)]
        _ShadowColor("Shadow Tint", Color) = (0.74, 0.65, 0.78, 1)
        _DeepShadowColor("Deep Shadow Tint", Color) = (0.56, 0.46, 0.62, 1)
        _ShadowThreshold("Cel Step Threshold", Range(-0.5, 0.8)) = 0.08
        _ShadowSmooth("Cel Step Smoothness", Range(0.005, 0.25)) = 0.038
        _ShadowStrength("Cast Shadow Blend", Range(0, 1)) = 0.88

        [Header(Face SDF)]
        [Toggle(_FACE_SDF_ON)] _IsFace("Use Face Shadow SDF", Float) = 0
        _FaceForward("Head Forward WS (Set by Script)", Vector) = (0, 0, 1, 0)
        _FaceRight("Head Right WS (Set by Script)", Vector) = (1, 0, 0, 0)
        _FaceSDFSmooth("Face SDF Softness", Range(0.005, 0.2)) = 0.04

        [Header(Hair And Specular)]
        [Toggle(_HAIR_SHEEN_ON)] _IsHair("Enable Hair Angel Ring", Float) = 0
        _SpecColor("Specular / Sheen Color", Color) = (1.0, 0.96, 0.86, 1)
        _SpecPower("Specular Tightness", Range(4, 128)) = 40
        _SpecIntensity("Specular Intensity", Range(0, 2)) = 0.65
        _HairSheenIntensity("Hair Sheen Intensity", Range(0, 1.5)) = 0.48

        [Header(Rim Light)]
        _RimColor("Rim Color", Color) = (1.0, 0.95, 0.86, 1)
        _RimThreshold("Rim Threshold", Range(0.1, 0.95)) = 0.62
        _RimSmooth("Rim Smoothness", Range(0.02, 0.4)) = 0.14
        _RimIntensity("Rim Intensity", Range(0, 1.5)) = 0.34

        [Header(Outline)]
        _OutlineColor("Outline Tint", Color) = (0.20, 0.14, 0.19, 1)
        _OutlineWidth("Outline Width (mm)", Range(0, 5)) = 1.35
        [Toggle(_USE_BAKED_OUTLINE_NORMALS)] _UseBakedNormals("Use Smoothed Normals (VertexColor)", Float) = 1

        [Header(Chakra Glow)]
        _GlowColor("Chakra Glow Color", Color) = (1.0, 0.55, 0.15, 1)
        _GlowIntensity("Chakra Glow Intensity", Range(0, 3)) = 0
        [HideInInspector] _CloneWave("Clone reveal", Vector) = (0,0,0,0)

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
        #include "VillageAtmosphere.hlsl"

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ILMMap);     SAMPLER(sampler_ILMMap);
        TEXTURE2D(_FaceSDFMap); SAMPLER(sampler_FaceSDFMap);
        TEXTURE2D(_BumpMap);    SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _UseNormalMap;
            half _BumpScale;
            half4 _ShadowColor;
            half4 _DeepShadowColor;
            half _ShadowThreshold;
            half _ZipperBias;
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
            float4 _CloneWave;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            float2 tailoring  : TEXCOORD1;
            half4  color      : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS  : SV_POSITION;
            float3 positionWS  : TEXCOORD0;
            half3  normalWS    : TEXCOORD1;
            float2 uv          : TEXCOORD2;
            half4  color       : COLOR;
            half   fogFactor   : TEXCOORD3;
            half4  tangentWS   : TEXCOORD4;
            float2 tailoring   : TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings BaseVert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            // Only V2 clothing reserves this atlas island for the metal zipper.
            // Keep it above the skinned cloth in both colour and depth passes.
            if (_ZipperBias > 0 && all(input.uv > float2(.83,.13)) && all(input.uv < float2(.99,.23)))
                output.positionWS += GetWorldSpaceNormalizeViewDir(output.positionWS) * (_ZipperBias*.001);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            half3 tWS = TransformObjectToWorldDir(input.tangentOS.xyz);
            output.tangentWS = half4(tWS, input.tangentOS.w * GetOddNegativeScale());
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.tailoring = input.tailoring;
            output.color = input.color;
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        // Pass 1: Razor-Crisp Smoothed Inverted-Hull Anime Outline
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
                output.tailoring = 0;
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.tangentWS = half4(1, 0, 0, 1);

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
                // Distance-compensated razor-clean manga ink width (thin in close-up, crisp at gameplay distance)
                float distScale = clamp(clipPos.w * 0.35, 0.42, 1.90);
                float extrude = 0.001 * _OutlineWidth * widthMask * distScale;

                worldPos += normalWS * extrude;
                clipPos = TransformWorldToHClip(worldPos);

                #if UNITY_REVERSED_Z
                    clipPos.z -= 0.000032;
                #else
                    clipPos.z += 0.000032;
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
                // Crisp, clean Storm-4 manga ink outline (clearly visible on jawline, bangs, collar & sleeves!)
                half3 tintedInk = baseCol * _OutlineColor.rgb * 0.85h;
                half3 inkCol = lerp(tintedInk, _OutlineColor.rgb, 0.52h);
                return half4(MixFog(inkCol, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        // Pass 2: Main High-Definition Anime Cel Shading Forward Pass (w/ Tangent Detail Normals!)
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
            #pragma shader_feature_local _NORMALMAP_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            // Distances in the rest pose, filtered by the projected pixel size.
            float Thread(float d, float radius, float px)
            {
                return saturate((radius - abs(d)) / px + .5) * saturate(2*radius/px);
            }

            half3 Jacket(half3 dye, float x, float h, float placket, float px)
            {
                half3 twill = half3(.041,.069,.127);
                half3 ink = half3(.006,.011,.024);
                half3 piping = half3(.88,.26,.049);
                float yoke = h - 1.236 - max(0,x-.047)*.46;
                float seam = x - .107 + .023*sin((h-.94)*12);
                float fold = h - .944 + x*.45;
                dye *= 1 - .28*Thread(fold,.010,px) + .16*Thread(fold-.015,.006,px)
                         - .22*Thread(h-.959-x*.34,.006,px)*smoothstep(.04,.12,x);
                dye = lerp(dye, twill, .83*smoothstep(-px,px,yoke)*(1-smoothstep(.138,.182,x)));
                dye = lerp(dye, ink, .7*Thread(yoke,.005,px));
                dye = lerp(dye, half3(.23,.32,.46), Thread(yoke-.007,.0016,px));
                // Split gold piping and twin arrowheads follow the jacket's rest UVs.
                float trim = smoothstep(.025,.055,x) * (1-smoothstep(.135,.175,x));
                float stripe = Thread(yoke-.015,.0022,px) * trim;
                float notch = abs(x-.115)*.76;
                float chevron = max(Thread(yoke-.042-notch,.003,px),Thread(yoke-.055-notch,.002,px));
                stripe += chevron * (1-smoothstep(.013,.024,abs(x-.115)));
                dye = lerp(dye, half3(.96,.45,.091), saturate(stripe));
                float side = smoothstep(-.006,.006,seam) * (1-smoothstep(1.16,1.227,h));
                dye = lerp(dye, twill, side*.95);
                dye = lerp(dye, ink, Thread(seam,.003,px) * (1-smoothstep(1.19,1.26,h)));
                dye = lerp(dye, ink, Thread(h-1.169,.009,px));
                dye = lerp(dye, piping, Thread(h-1.18,.0024,px));
                dye = lerp(dye, ink, placket*Thread(x,.011,px));
                float stitch = Thread(frac(h*110)-.5,.26,px*110);
                return lerp(dye, half3(.53,.40,.26), placket*stitch*Thread(x-.009,.00135,px));
            }

            half3 Tailor(half3 baseDye, float2 pattern, float px)
            {
                half3 dye = baseDye;
                float h = pattern.y;
                float x = abs(pattern.x - (pattern.x < 3 ? 2 : 4));
                half3 piping = half3(.88,.26,.049);
                if (pattern.x > 5)
                {
                    float outer = pattern.x - 6.145;
                    float crease = h - .46 + .032*sin(42*outer);
                    dye *= 1 - .29*Thread(crease,.012,px) - .20*Thread(crease+.033,.006,px);
                    dye *= 1 + .17*Thread(crease-.015,.006,px);
                    dye = lerp(dye, half3(.006,.011,.024), .74*smoothstep(-.009,.014,outer));
                    dye = lerp(dye, piping, Thread(outer+.011,.002,px));
                }
                else if (x > .184)
                {
                    // Chevron seams at the bicep and compression folds by the elbow.
                    float s = x + abs(h-1.32)*.47;
                    dye *= 1 - .30*Thread(s-.445,.010,px) + .16*Thread(s-.462,.006,px);
                    dye = lerp(dye, half3(.041,.069,.127), .72*Thread(s-.355,.023,px));
                    dye = lerp(dye, piping, .76*Thread(s-.335,.003,px));
                }
                else dye = Jacket(baseDye, x, h, pattern.x < 3 ? 1 : 0, px);
                return dye;
            }

            half4 CelFrag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 geomN = normalize(input.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 n = geomN;

                #if defined(_NORMALMAP_ON) && !defined(_FACE_SDF_ON)
                    half3 tWS = normalize(input.tangentWS.xyz);
                    half3 bWS = normalize(cross(geomN, tWS) * input.tangentWS.w);
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                    n = normalize(nTS.x * tWS + nTS.y * bWS + nTS.z * geomN);
                #endif

                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half4 ilm = SAMPLE_TEXTURE2D(_ILMMap, sampler_ILMMap, input.uv);
                #if defined(_NORMALMAP_ON) && !defined(_HAIR_SHEEN_ON) && !defined(_FACE_SDF_ON)
                    float px = clamp(length(fwidth(input.tailoring)), .0007, .042);
                    if (_ZipperBias > 0 && input.tailoring.x > 1)
                        albedo = Tailor(albedo, input.tailoring, px);
                #endif

                half metalMask = ilm.r;
                half aoMask = ilm.g;
                half specMask = ilm.b;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lightDir = normalize(mainLight.direction);
                half shadowAtten = lerp(1.0h, mainLight.shadowAttenuation, _ShadowStrength * (1.0h - GetMainLightShadowFade(input.positionWS)));

                half litFactor = 1.0h;
                half deepFactor = 1.0h;

                #if defined(_FACE_SDF_ON)
                    float3 headFwd = normalize(float3(_FaceForward.x, 0.0, _FaceForward.z) + float3(0, 0, 1e-5));
                    float3 headRight = normalize(float3(_FaceRight.x, 0.0, _FaceRight.z) + float3(1e-5, 0, 0));
                    float3 lightXZ = normalize(float3(lightDir.x, 0.0, lightDir.z) + float3(0, 0, 1e-5));

                    float fDotL = dot(headFwd, lightXZ);
                    float rDotL = dot(headRight, lightXZ);

                    float2 sdfUV = input.uv;
                    if (rDotL < 0.0)
                        sdfUV.x = 1.0 - sdfUV.x;

                    half sdfThreshold = SAMPLE_TEXTURE2D(_FaceSDFMap, sampler_FaceSDFMap, sdfUV).r;
                    half lightProg = saturate(fDotL * 0.5 + 0.5);
                    half sdfLit = smoothstep(sdfThreshold - _FaceSDFSmooth, sdfThreshold + _FaceSDFSmooth, lightProg);
                    if (input.uv.y < 0.28h)
                    {
                        litFactor = lerp(0.86h, 1.0h, shadowAtten);
                        deepFactor = 1.0h;
                    }
                    else
                    {
                        litFactor = sdfLit * lerp(0.58h, 1.0h, shadowAtten);
                        deepFactor = smoothstep(0.05h, 0.45h, litFactor);
                    }
                #else
                    half ndotl = dot(n, lightDir);
                    half halfLambert = ndotl * 0.5h + 0.5h;
                    // Crisp 2-tier anime cel shading modulated by baked AO + real shadow map!
                    half celCoord = (halfLambert * lerp(0.50h, 1.0h, aoMask)) * lerp(0.28h, 1.0h, shadowAtten);
                    half thresh = _ShadowThreshold * 0.5h + 0.45h;
                    litFactor = smoothstep(thresh - _ShadowSmooth, thresh + _ShadowSmooth, celCoord);
                    deepFactor = smoothstep(thresh - 0.22h, thresh - 0.10h, celCoord);
                #endif

                half3 shadowTint = lerp(_DeepShadowColor.rgb, _ShadowColor.rgb, deepFactor);
                #if !defined(_FACE_SDF_ON)
                    // Separate dyed surfaces from black ink in open shade.
                    half bounce = saturate(.49h + .29h*geomN.y + .22h*dot(geomN,lightDir));
                    shadowTint = lerp(shadowTint,half3(.69h,.73h,.92h),.22h+.28h*bounce);
                #endif
                half3 lightTint = lerp(shadowTint, half3(1.05h, 1.02h, 0.97h), litFactor);
                // AAA Genshin/Storm-4 Warm Subsurface Terminator Band along cel shadow boundary (alive glowing skin & vivid cloth!)
                half sssBand = litFactor * (1.0h - litFactor) * 4.0h;
                #if defined(_FACE_SDF_ON)
                    lightTint += half3(0.28h, 0.08h, 0.045h) * sssBand * 0.64h;
                #else
                    lightTint += half3(0.16h, 0.07h, 0.025h) * sssBand * 0.40h;
                #endif
                half3 envSun = lerp(half3(1.0h, 1.0h, 1.0h), clamp(mainLight.color, 0.35h, 1.28h), 0.50h);
                half3 rgb = albedo * lightTint * envSun;
                rgb *= VillageSun(VillageCloud(input.positionWS,lightDir) * litFactor * .55h);

                // Balanced sky/warm ambient fill for luminous shadow readability
                rgb += albedo * SampleSH(n) * (0.16h * aoMask);

                // Crisp Stylized Specular strictly on metallic/high-spec parts + soft velvety wrap sheen on matte cloth!
                // Eliminates ugly glossy grey oval smudges on matte black tracksuit fabric while keeping steel headband razor-crisp!
                half3 halfVec = SafeNormalize(lightDir + viewDir);
                half ndoth = saturate(dot(n, halfVec));
                half sharpMask = smoothstep(0.18h, 0.34h, max(metalMask, specMask));
                half specSharp = pow(ndoth, max(8.0h, _SpecPower * lerp(0.75h, 1.85h, metalMask)));
                half specStep = smoothstep(0.78h, 0.89h, specSharp) * sharpMask;
                half3 metalTint = lerp(_SpecColor.rgb, half3(0.88h, 0.94h, 1.00h) * (albedo + 0.35h), metalMask);
                rgb += specStep * metalTint * (_SpecIntensity * (metalMask * 1.65h + specMask * 0.32h)) * lerp(0.25h, 1.0h, litFactor);
                // Delicate soft cotton/skin sheen only on sunlit side (never produces hard plastic blob!)
                half softSheen = pow(ndoth, 10.0h) * specMask * (1.0h - sharpMask) * 0.14h * _SpecIntensity * litFactor;
                rgb += softSheen * _SpecColor.rgb;

                // Subtle brushed-steel sky reflection sheen on headband plate even when turned slightly from sun
                if (metalMask > 0.45h)
                {
                    half3 refl = reflect(-viewDir, n);
                    half skyRefl = saturate(refl.y * 0.5h + 0.5h);
                    rgb += metalMask * lerp(half3(0.10h, 0.12h, 0.16h), half3(0.32h, 0.38h, 0.46h), skyRefl) * aoMask * 0.42h;
                }

                // Crisp Genshin / Storm Connections Hair Angel-Ring Halo (dual luminous sunlit crown bands!)
                #if defined(_HAIR_SHEEN_ON)
                    half viewLift = saturate(1.0h - abs(dot(n, viewDir) - 0.54h) * 2.4h);
                    half sheenBand = specMask * smoothstep(0.40h, 0.70h, ndoth) * viewLift;
                    rgb += sheenBand * _SpecColor.rgb * _HairSheenIntensity * 1.15h * lerp(0.35h, 1.0h, litFactor);
                    half skyArc = smoothstep(.34h,.56h,n.y)*(1-smoothstep(.57h,.74h,n.y));
                    rgb += half3(.28h,.21h,.082h)*skyArc*aoMask*litFactor*_HairSheenIntensity;
                    half band = dot(geomN, normalize(half3(-viewDir.x*.32h,1,-viewDir.z*.32h)));
                    half glint = (1-smoothstep(.032h,.116h,abs(band-.20h))) * saturate(ndoth+.26h);
                    rgb += half3(.56h,.38h,.115h) * glint * aoMask * _HairSheenIntensity;
                #endif

                // Additional warm point lights (Ichiraku lanterns & Konoha street glow!)
                #ifdef _ADDITIONAL_LIGHTS
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light addL = GetAdditionalLight(li, input.positionWS);
                        half addNdl = saturate(dot(n, addL.direction) * 0.5h + 0.5h);
                        half power = addL.distanceAttenuation * addNdl * .65h;
                        rgb += albedo * addL.color * (power / (1 + power));
                    }
                #endif

                // Crisp Anime Silhouette Rim Light
                half fresnel = 1.0h - saturate(dot(geomN, viewDir));
                half rim = smoothstep(_RimThreshold, _RimThreshold + _RimSmooth, fresnel) * saturate(dot(geomN, lightDir) + 0.48h) * lerp(0.35h, 1.0h, shadowAtten);
                #if defined(_FACE_SDF_ON)
                    rim *= 0.32h;
                #endif
                rgb += rim * _RimColor.rgb * _RimIntensity;
                // Cool skylight picks out the silhouette in shade. Warm ground
                // bounce lifts the underside of the jacket and hands.
                half skyEdge = fresnel*fresnel*saturate(geomN.y*.67h+.53h);
                // Grazing diffuse reflection stays visible on dark fabric even in shade.
                #if !defined(_FACE_SDF_ON) && !defined(_HAIR_SHEEN_ON)
                    half velvet = (1.0h - smoothstep(.02h,.21h,max(albedo.r,max(albedo.g,albedo.b)))) * (1.0h-metalMask);
                    half wrap = saturate(.47h + .37h * n.y + .29h * dot(n,lightDir));
                    rgb += half3(.054h,.083h,.14h) * velvet * aoMask * (.44h * wrap + .82h * skyEdge);
                #endif
                rgb += aoMask * (half3(.058h,.081h,.124h) * skyEdge * (1.0h-.69h*litFactor)
                    + albedo * half3(.127h,.072h,.039h) * saturate(-n.y));

                // Dynamic Fresnel Chakra Aura Glow (sleek silhouette rim without washing out character face/outfit!)
                if (_GlowIntensity > 0.005h)
                {
                    half auraEdge = pow(fresnel, 3.0h) * 1.25h + 0.015h;
                    rgb += _GlowColor.rgb * (_GlowIntensity * auraEdge);
                }

                if (_CastLight.w > .001h)
                {
                    float3 delta = _CastOrigin.xyz - input.positionWS;
                    half local = saturate(1 - dot(delta,delta)*_CastOrigin.w);
                    half wrapLight = saturate(.26h + .74h * dot(geomN,SafeNormalize(delta)));
                    half edge = smoothstep(.32h,.78h,fresnel);
                    half energy = wrapLight * local * _CastLight.w;
                    #if defined(_FACE_SDF_ON)
                        energy *= .48h;
                    #endif
                    rgb += _CastLight.rgb * energy * (.12h + edge * .87h + .24h*albedo);
                }
                // A moving band resolves a summoned copy from amber into fabric.
                if (_CloneWave.w > .5)
                {
                    float3 p = input.positionWS - _CloneWave.xyz;
                    float boundary = p.y + .054*sin(15*p.x + 8*p.z) + .025*sin(37*p.z - 19*p.x);
                    half reveal = smoothstep(-.11,.09,boundary);
                    half3 gold = half3(1,.39,.046);
                    rgb = lerp(rgb, gold*(.27h + .79h*fresnel) + albedo*.47h, reveal);
                    rgb += half3(1.9,1.05,.26)*(1-smoothstep(.01,.072,abs(boundary)));
                    rgb += gold * (.44h * smoothstep(.59h,.93h,fresnel));
                }
                return half4(VillageAir(rgb, input.positionWS, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        // Pass 3: Shadow Caster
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
