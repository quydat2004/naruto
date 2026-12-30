Shader "Naruto/VerticalSlice/VillagePalette"
{
    Properties { [MainTexture] _BaseMap ("Village atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "../../Rendering/Shaders/VillageAtmosphere.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float3 vertex : POSITION;
                half3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 lightFog : TEXCOORD1;
                float3 pos : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, o);
                o.pos = TransformObjectToWorld(IN.vertex);
                o.positionCS = TransformWorldToHClip(o.pos);
                o.uv = IN.uv;
                half3 n = TransformObjectToWorldNormal(IN.normal);
                o.normalWS = n;
                half ndl = dot(n, GetMainLight().direction);
                half sun = smoothstep(-0.07h, 0.12h, ndl) * (0.56h + 0.21h*saturate(ndl));
                // Palette rows two and five contain paper panes and ribbed lanterns.
                half row = floor((1.0h-IN.uv.y)*8.0h);
                half glow = row == 5 ? 1.38h : (row == 2 ? 0.44h : 0.0h);
                half floorLight = .5h+.5h*sin(o.pos.y*1.45 + dot(o.pos.xz,float2(.31,.42)));
                glow *= .76h + floorLight*.39h;
                half fill = .44h+.19h*n.y+.052h*floorLight;
                o.lightFog = half4(sun,fill,glow,ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                albedo *= lerp(half3(1.0h, 1.0h, 1.0h), _VillageWallTint.rgb, saturate(_VillageWallTint.a));
                Light sun = GetMainLight();
                half fade = GetMainLightShadowFade(i.pos);
                half visibility = 1;
                UNITY_BRANCH if (fade < 1)
                    visibility = lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.pos)),1.0h,fade);
                half3 N = normalize(i.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(i.pos);
                half3 shade = half3(.78h,.88h,1.12h) * i.lightFog.y;
                half3 sunVis = sun.color * visibility * VillageSun(VillageCloud(i.pos, sun.direction));
                half3 lit = shade + i.lightFog.x * sunVis;
                half3 paper = albedo * i.lightFog.z * half3(1.04h,.82h,.58h);
                // Crisp Genshin sunlit rim along eaves, rafters & wooden signboards!
                half rim = pow(1.0h - saturate(dot(N, V)), 3.6h) * 0.16h * saturate(dot(N, sun.direction) + 0.35h) * visibility;
                half3 rgb = albedo * lit + paper * (1.0h - .32h * i.lightFog.x * visibility) + half3(1.0h,.91h,.74h) * rim;
                return half4(VillageAir(rgb,i.pos,i.lightFog.w),1);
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
                OUT.positionCS = TransformWorldToHClip(TransformObjectToWorld(IN.positionOS.xyz));
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
