Shader "Naruto/VerticalSlice/VillagePalette"
{
    Properties { [MainTexture] _BaseMap ("Village atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 lightFog : TEXCOORD1;
                float3 pos : TEXCOORD2;
            };

            Varyings vert(float3 vertex : POSITION, half3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToWorld(vertex);
                o.positionCS = TransformWorldToHClip(o.pos);
                o.uv = uv;
                half3 n = TransformObjectToWorldNormal(normal);
                half ndl = dot(n, GetMainLight().direction);
                half sun = smoothstep(-0.07h, 0.12h, ndl) * (0.54h + 0.19h*saturate(ndl));
                // Palette rows two and five contain paper panes and ribbed lanterns.
                half row = floor((1.0h-uv.y)*8.0h);
                half glow = row == 5 ? 1.25h : (row == 2 ? 0.38h : 0.0h);
                o.lightFog = half4(sun, 0.46h + 0.16h*n.y, glow, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.pos));
                half3 shade = half3(.90h,.94h,1.1h)*i.lightFog.y;
                half3 lit = shade + i.lightFog.x * sun.color * sun.shadowAttenuation;
                return half4(MixFog(albedo*(lit+i.lightFog.z),i.lightFog.w),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
    }
}
