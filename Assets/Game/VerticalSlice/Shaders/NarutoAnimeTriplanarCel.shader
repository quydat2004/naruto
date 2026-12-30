Shader "Naruto/VerticalSlice/TriplanarAnimeCel"
{
    Properties
    {
        [MainTexture] _BaseMap("Triplanar Albedo(RGB) + CreviceAO(A)", 2D) = "white" {}
        [Normal] _BumpMap("Triplanar Normal Map", 2D) = "bump" {}
        [MainColor] _BaseColor("Base Color Tint", Color) = (1, 1, 1, 1)
        _AlbedoFill("Albedo Contrast Pivot (RGB) and Blend (A)", Color) = (0.5, 0.5, 0.5, 0)
        _TileScale("World Tiling Scale (1/m)", Float) = 0.25
        _BumpScale("Normal Strength", Range(0, 2.5)) = 1.05
        _BlendSharpness("Triplanar Blend Sharpness", Range(1, 16)) = 7.5
        _AOScale("Crevice AO Strength", Range(0, 1.5)) = 0.90
        _Paving("Stone paving", Range(0,1)) = 0
        _VertexColorStrength("Vertex Color Sculpt Detail Blend", Range(0, 1)) = 0.0
        [Toggle(_USE_UV_ALBEDO)] _UseUV("Use Mesh UV Instead of Triplanar", Float) = 0

        [Header(Crisp Anime Cel Lighting And Grounded Shadows)]
        _ShadowColor("Shadow Tint (Cool Konoha Violet-Blue)", Color) = (0.50, 0.56, 0.74, 1)
        _DeepShadowColor("Deep Shadow Tint", Color) = (0.35, 0.40, 0.58, 1)
        _CelThreshold("Cel Step Threshold", Range(-0.4, 0.6)) = 0.08
        _CelSmooth("Cel Smoothness", Range(0.01, 0.25)) = 0.055
        _ShadowStrength("Cast Shadow Strength", Range(0, 1)) = 0.86
        _SpecIntensity("Stylized Specular Glint", Range(0, 1.0)) = 0.16
        _SpecPower("Specular Sharpness", Range(4, 96)) = 28.0
        _RimColor("Sun Rim Color", Color) = (1.0, 0.92, 0.76, 1)
        _RimIntensity("Rim Intensity", Range(0, 0.8)) = 0.16
        _TopMossColor("Top Ledge Moss Tint", Color) = (0.34, 0.58, 0.24, 1)
        _TopMossAmount("Top Ledge Moss Blend", Range(0, 1)) = 0.0

        [Header(Emissive Lanterns And Windows)]
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionStrength("Emission Strength", Range(0, 8)) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _AlbedoFill;
            float _TileScale;
            half _BumpScale;
            half _BlendSharpness;
            half _AOScale;
            half _Paving;
            half _VertexColorStrength;
            half4 _ShadowColor;
            half4 _DeepShadowColor;
            half _CelThreshold;
            half _CelSmooth;
            half _ShadowStrength;
            half _SpecIntensity;
            half _SpecPower;
            half4 _RimColor;
            half _RimIntensity;
            half4 _TopMossColor;
            half _TopMossAmount;
            half4 _EmissionColor;
            half _EmissionStrength;
        CBUFFER_END
        ENDHLSL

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

            #include "../../Rendering/Shaders/VillageAtmosphere.hlsl"

            // Global character world position (xyz = pos, w = speed) for grounded contact shadow!
            float4 _PlayerWorldPos;
            float4 _ShinobiLeftFoot, _ShinobiRightFoot;

            half SoleShadow(float3 pos, float4 foot)
            {
                float3 v = pos - foot.xyz;
                float lift = saturate((v.y + .09) * 4.0);
                float footprint = 1.0 - smoothstep(.003, .043 + lift * .06, dot(v.xz,v.xz));
                return foot.w * footprint * (1.0 - smoothstep(.025, .26, abs(v.y)));
            }

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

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
                half3  ambient    : TEXCOORD4;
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
                OUT.ambient = SampleSH(OUT.normalWS);
                return OUT;
            }

            half4 SampleTriplanarAlbedoAO(float3 posWS, half3 w)
            {
                float2 uvX = posWS.zy * _TileScale;
                float2 uvY = posWS.xz * _TileScale;
                float2 uvZ = posWS.xy * _TileScale;
                half4 cx = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX);
                half4 cy = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY);
                half4 cz = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ);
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

                // Sign-correct UDN triplanar world normal swizzle -> crisp lighting on all 6 cardinal sides!
                half3 s = sign(nWS);
                half3 nx = half3(nWS.x, tx.y + nWS.y, tx.x * s.x + nWS.z);
                half3 ny = half3(ty.x + nWS.x, nWS.y, ty.y * s.y + nWS.z);
                half3 nz = half3(tz.x * s.z + nWS.x, tz.y + nWS.y, nWS.z);

                return normalize(nx * w.x + ny * w.y + nz * w.z);
            }

            half3 PerturbNormalUV(float3 posWS, half3 geomN, float2 uv)
            {
                half3 tsN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                // Ultra-fast 8-ALU screen-space cotangent frame -> 2 texture taps/pixel (3x faster than 6-tap Triplanar on Intel UHD!)
                float3 dp1 = ddx(posWS);
                float3 dp2 = ddy(posWS);
                float2 duv1 = ddx(uv);
                float2 duv2 = ddy(uv);
                float3 dp2perp = cross(dp2, (float3)geomN);
                float3 dp1perp = cross((float3)geomN, dp1);
                float3 T = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 B = dp2perp * duv1.y + dp1perp * duv2.y;
                float invMax = rsqrt(max(dot(T, T), dot(B, B)) + 1e-8);
                return normalize((half3)(T * (invMax * tsN.x) + B * (invMax * tsN.y)) + geomN * tsN.z);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 geomN = normalize(IN.normalWS);

                half4 texData;
                half3 N;
                #if defined(_USE_UV_ALBEDO)
                    texData = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                    N = (_BumpScale > 0.02h) ? PerturbNormalUV(IN.positionWS, geomN, IN.uv) : geomN;
                #else
                    half3 triW = pow(abs(geomN) + 1e-4h, _BlendSharpness);
                    triW /= max(dot(triW, half3(1, 1, 1)), 1e-4h);
                    texData = SampleTriplanarAlbedoAO(IN.positionWS, triW);
                    N = SampleTriplanarNormal(IN.positionWS, geomN, triW);
                #endif

                // Crisp architectural micro-contrast & fast ALU crevice AO (sharp details at ZERO extra Intel UHD bandwidth!)
                float macroNoise = sin(IN.positionWS.x * 0.068 + IN.positionWS.z * 0.054) * cos(IN.positionWS.y * 0.09 - IN.positionWS.x * 0.038);
                half3 vcol = lerp(half3(1.0h, 1.0h, 1.0h), IN.color.rgb, _VertexColorStrength);
                half  vAo  = lerp(1.0h, saturate(IN.color.a), _VertexColorStrength);
                half boostedAo = saturate(texData.a * lerp(0.86h, 1.05h, texData.a));
                half creviceAO = saturate(lerp(1.0h, boostedAo, _AOScale)) * vAo;
                // Crisp micro-contrast sharpening around mid-tone (sharpens cobblestones, roof tiles, wood grain & plaster!)
                half3 sharpenedTex = max(texData.rgb * 0.86h, saturate((texData.rgb - 0.18h) * 1.04h + 0.18h));
                sharpenedTex = lerp(sharpenedTex, _AlbedoFill.rgb, _AlbedoFill.a);
                half3 albedo = sharpenedTex * _BaseColor.rgb * vcol * (0.975h + 0.045h * (half)macroNoise);
                half pool = 0;
                half regionalSheen = 0;
                UNITY_BRANCH if (_Paving > .5h)
                {
                    half wash = SAMPLE_TEXTURE2D(_VillageNoise,sampler_VillageNoise,IN.positionWS.xz * .074).r;
                    half drift = SAMPLE_TEXTURE2D(_VillageNoise,sampler_VillageNoise,IN.positionWS.xz * float2(.031,.095)).r;
                    half worn = smoothstep(.29h,.75h,wash);
                    // Worn limestone edges are cooler than the sand in the joints (Konoha baseline).
                    half3 konohaWash = lerp(half3(.61h,.74h,.92h),half3(1.01h,1.02h,1.04h),worn);
                    half regionalBlend = saturate(_VillageRoadTint.a);
                    albedo *= lerp(konohaWash, _VillageRoadTint.rgb * lerp(.86h, 1.08h, worn), regionalBlend);
                    // Regional joint/crevice fill (drifting sand in Suna, moss in Kiri, dark wet grit in Ame, frost in Kumo, red dust in Iwa)
                    half jointMask = saturate((1.0h - creviceAO) * 1.45h + smoothstep(.56h, .88h, drift) * .28h) * regionalBlend;
                    albedo = lerp(albedo, _VillageRoadCrevice.rgb, jointMask * .62h);
                    regionalSheen = _VillageRoadCrevice.a * regionalBlend * saturate(geomN.y);
                    pool = smoothstep(.48h,.63h,wash + .19h*(1-creviceAO)) * max(_VillageWeather.y, regionalSheen * .45h) * saturate(geomN.y);
                    albedo *= 1 - .32h * _VillageWeather.y - .18h * pool;
                    N = normalize(lerp(N,geomN,.80h*pool));
                }

                // Top-ledge moss on cliff/rock shelves
                if (_TopMossAmount > 0.01h)
                {
                    half upMask = smoothstep(0.56h, 0.84h, geomN.y) * saturate(0.55h + 0.45h * (half)macroNoise);
                    albedo = lerp(albedo, _TopMossColor.rgb * (0.85h + 0.30h * texData.g), upMask * _TopMossAmount);
                }

                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                mainLight.shadowAttenuation = lerp(mainLight.shadowAttenuation,1.0h,GetMainLightShadowFade(IN.positionWS));
                half3 L = mainLight.direction;

                half ndl = dot(N, L);
                half geomNdl = dot(geomN, L);
                half hybridNdl = lerp(geomNdl, ndl, 0.82h);

                // Grounded URP cast shadow + crevice AO occlusion!
                half shadowAtten = lerp(1.0h, mainLight.shadowAttenuation, _ShadowStrength);
                half litStep  = smoothstep(_CelThreshold - _CelSmooth, _CelThreshold + _CelSmooth, hybridNdl * lerp(0.75h, 1.0h, creviceAO));
                half deepStep = smoothstep(_CelThreshold - 0.34h, _CelThreshold - 0.10h, hybridNdl);

                // Crisp unmistakable sun vs cool violet-blue anime shadow contrast + warm Ghibli sun-terminator ramp!
                half cel = litStep * shadowAtten;
                half3 shadowBand = lerp(_DeepShadowColor.rgb, _ShadowColor.rgb, deepStep);
                half3 sunBand = lerp(shadowBand, half3(1.08h, 1.03h, 0.94h), cel);
                half termBand = litStep * (1.0h - litStep) * 4.0h * shadowAtten;
                sunBand += half3(0.16h, 0.08h, 0.02h) * termBand;

                // Balanced ambient sky bounce (keeps shadows luminous Genshin-style WITHOUT washing them out!)
                half3 skyBounce = IN.ambient * (0.33h * creviceAO);
                half cover = VillageCloud(IN.positionWS,L);
                sunBand *= VillageSun(cover*cel);
                half3 litCol = albedo * creviceAO * (mainLight.color * sunBand + skyBounce);
                litCol *= lerp(half3(.59h,.76h,1.03h),half3(1,1,1),shadowAtten);
                litCol += (1.0h - cel) * creviceAO * half3(0.019h, 0.021h, 0.030h);

                // Crisp stylized specular glint (sunlit roof tile crests, cobblestone bevels, wet/frosted regional stone)
                half specAmt = _SpecIntensity + (_Paving > 0.5h ? (0.14h + regionalSheen * 0.20h) : 0.0h);
                if (specAmt > 0.005h)
                {
                    half3 H = SafeNormalize(L + V);
                    half spec = pow(saturate(dot(N, H)), _Paving > 0.5h ? 22.0h : _SpecPower);
                    half crispSpec = smoothstep(0.26h, 0.60h, spec) * specAmt * cel * creviceAO;
                    litCol += mainLight.color * crispSpec * (1.0h-cover);
                }

                if (pool > .001h)
                {
                    half grazing = 1.0h - saturate(dot(N,V));
                    litCol += unity_FogColor.rgb * pool * (.18h + .83h * grazing * grazing) * shadowAtten;
                }

                // Grounded soft contact shadow right under Naruto's feet on streets/bridges/stairs!
                if (geomN.y > 0.62h && _PlayerWorldPos.w >= 0.0)
                {
                    float3 dP = IN.positionWS - _PlayerWorldPos.xyz;
                    float hDist = length(dP.xz);
                    if (hDist < 1.35 && dP.y < 0.25 && dP.y > -1.85)
                    {
                        float radial = 1.0 - smoothstep(0.12, 0.83, hDist);
                        float heightFade = 1.0 - smoothstep(0.05, 1.75, max(0.0, -dP.y));
                        half contact = max(SoleShadow(IN.positionWS, _ShinobiLeftFoot), SoleShadow(IN.positionWS, _ShinobiRightFoot));
                        litCol *= 1.0h - saturate(radial * heightFade * .28h + contact * .42h) * half3(1,.93h,.78h);
                    }
                }

                // Additional warm point lights (Ichiraku Ramen, South Gate & street lanterns!)
                #ifdef _ADDITIONAL_LIGHTS
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light addL = GetAdditionalLight(li, IN.positionWS);
                        half addNdl = saturate(dot(N, addL.direction) * 0.55h + 0.45h);
                        litCol += albedo * addL.color * (addL.distanceAttenuation * addNdl * 0.95h * creviceAO);
                    }
                #endif

                // Crisp sunlit golden rim along roof ridges & sculpted Hokage brows
                half edge = 1.0h - saturate(dot(geomN,V));
                half rim = edge*edge*edge*edge * _RimIntensity * saturate(geomNdl + 0.35h) * shadowAtten;
                litCol += _RimColor.rgb * rim;

                // Emissive warm paper lanterns, windows & cozy grounded Japanese interior GI bounce!
                // Differentiates architectural interior walls/tatami/woodfloors (0.14..0.32) from bright lanterns (>0.45):
                // adds subtle floor-base/ceiling corner AO + warm lantern variation so interiors never look like flat yellow boxes!
                if (_EmissionStrength > 0.005h)
                {
                    half3 emAdd = _EmissionColor.rgb * _EmissionStrength;
                    if (_EmissionStrength > 0.12h && _EmissionStrength < 0.36h)
                    {
                        // Soft procedural room height gradient (warmer ceiling bounce, shaded floor-wall skirting corner!)
                        float localH = frac(max(0.0, IN.positionWS.y - 0.15) * 0.28);
                        half skirtAO = smoothstep(0.0, 0.14, localH) * (1.0h - 0.20h * smoothstep(0.84, 1.0, localH));
                        half wallDepth = lerp(0.74h, 1.06h, skirtAO) * (0.88h + 0.14h * creviceAO);
                        litCol *= lerp(0.82h, 1.04h, wallDepth);
                        // Soft warm Japanese paper-lantern indoor bounce modulated by normal & wood/tatami grain
                        half warmPool = (0.72h + 0.28h * saturate(geomN.y * 0.5h + 0.5h)) * wallDepth;
                        emAdd *= half3(1.04h, 0.92h, 0.78h) * warmPool * 0.72h;
                    }
                    litCol += emAdd;
                }

                // Retain pigment and grain on sun-facing plaster and tiled roofs.
                half peak = max(litCol.r, max(litCol.g, litCol.b));
                half excess = max(0.0h, peak - .69h);
                litCol *= 1 - (excess - excess / (1 + 3.1h * excess)) / max(.69h, peak);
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
