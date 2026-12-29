Shader "Naruto/SkillInk"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+16" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Output Vert(Input v)
            {
                Output o;
                o.vertex = TransformObjectToHClip(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                // Cross section of a brush stroke. An opaque ink edge reads against
                // daylight, while the broad, translucent fringe lights up dark scenes.
                half d = abs(i.uv.x);
                half aa = clamp(0.55h * fwidth(i.uv.x), 0.01h, 0.38h);
                half edge = 1 - smoothstep(0.50h - aa, 0.50h + aa, d);
                half core = 1 - smoothstep(0.18h - aa, 0.18h + aa, d);
                half halo = (1 - d) * (1 - d);
                half3 tint = i.color.rgb;
                half body = 1 - smoothstep(0.35h - aa, 0.35h + aa, d);
                half3 ink = tint * lerp(0.16h, 0.95h, body);
                half3 light = lerp(ink, half3(1.7,1.85,2), saturate(i.uv.y) * core);
                half opacity = edge * i.color.a;
                return half4(light * opacity + tint * halo * i.color.a * 0.44h, opacity);
            }
            ENDHLSL
        }
    }
}
