Shader "Leaf/StreetLit"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Shade("Violet shadow", Color) = (0.719, 0.651, 0.784, 1)
        _AerialColor("Aerial haze color", Color) = (0.555, 0.702, 0.806, 1)
        _AerialStart("Aerial start distance", Float) = 4.0
        _AerialRate("Aerial density", Float) = 0.017
        _AerialMax("Aerial max blend", Range(0, 1)) = 0.74
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Face Cull", Float) = 2
        [Enum(UnityEngine.Rendering.CullMode)] _ShadowCull("Shadow Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _Shade;
            half4 _AerialColor;
            half _AerialStart;
            half _AerialRate;
            half _AerialMax;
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
            half   fogFactor  : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings StreetVert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.color = input.color;
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "StreetForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex StreetVert
            #pragma fragment StreetFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 StreetFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 n = normalize(input.normalWS);
                half3 albedo = max(input.color.rgb, half3(0.008h, 0.008h, 0.008h)) * _BaseColor.rgb;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half diffuse = dot(n, mainLight.direction);
                half sh = mainLight.shadowAttenuation;
                half t = diffuse * 0.79h + 0.21h;
                half key = smoothstep(0.24h, 0.292h, t) * lerp(0.18h, 1.0h, sh);
                half sun = smoothstep(0.754h, 0.816h, t) * sh;
                half3 amount = lerp(_Shade.rgb, half3(0.96h, 0.911h, 0.942h), key) + sun * half3(0.14h, 0.117h, 0.077h);
                half3 sunColor = lerp(1.0h, clamp(mainLight.color, 0.21h, 1.28h), 0.42h);
                half3 rgb = albedo * amount * sunColor;

                half d = saturate((distance(input.positionWS, GetCameraPositionWS()) - _AerialStart) * _AerialRate);
                rgb = lerp(rgb, _AerialColor.rgb, d * _AerialMax);
                return half4(MixFog(rgb, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }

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
            #pragma multi_compile_instancing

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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex StreetVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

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
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _BaseColor;
            struct v { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float4 c : COLOR; };
            v vert(appdata_full a)
            {
                v o;
                o.pos = UnityObjectToClipPos(a.vertex);
                o.n = UnityObjectToWorldNormal(a.normal);
                o.c = a.color;
                return o;
            }
            float4 frag(v i) : SV_Target
            {
                float3 c = i.c.rgb * _BaseColor.rgb;
                return float4(c * (0.69 + 0.31 * smoothstep(0.13, 0.18, dot(normalize(i.n), float3(-0.41, 0.71, -0.55)))), 1.0);
            }
            ENDCG
        }
    }
}
