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
            #pragma target 3.0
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
            half4 Smoke(float2 q, half4 col)
            {
                // Clustered signed distances give each billow an inked contour
                // and a second scalloped edge where the light rolls into shade.
                float d = min(length(q-float2(-.43,-.09))-.46, length(q-float2(.42,.04))-.49);
                d = min(d,length(q-float2(-.12,.31))-.55);
                d = min(d,length(q-float2(.06,-.27))-.53);
                d = min(d,length(q-float2(-.42,.31))-.36);
                float aa = clamp(fwidth(d), .008, .13);
                float bright = min(length(q-float2(.26,.46))-.52,length(q-float2(-.38,.34))-.63);
                half3 body = lerp(half3(.34,.43,.60),col.rgb,1-smoothstep(-aa,aa,bright));
                body += half3(.22,.14,.06)*smoothstep(.21,.65,q.y);
                body = lerp(body, half3(.12,.16,.25), smoothstep(-.048-aa,-.048+aa,d));
                half a = col.a*(1-smoothstep(-aa,aa,d));
                return half4(body*a,a);
            }

            half4 SealMark(float2 q, half4 col)
            {
                float r = length(q);
                float a = atan2(q.y,q.x+.00001);
                float aa = clamp(fwidth(r),.006,.11);
                float edge = min(abs(r-.88)-.016,abs(r-.74)-.009);
                float tick = max(abs(r-.806)-.047,abs(sin(a*18))-.21);
                float petal = max(abs(r-.49)-.21,abs(sin(a*3))-.42*(1-abs(r-.49)*4.6));
                float d = min(min(edge,tick),min(petal,abs(r-.25)-.017));
                float shape = 1-smoothstep(-aa,aa,d);
                half3 light = lerp(col.rgb, half3(1.9,1.46,.62), shape*.86);
                half alpha = col.a*(shape*.88+.16*max(0,1-r));
                return half4(light*alpha + col.rgb*exp2(-abs(d)*29)*col.a*.46,alpha);
            }

            half4 Frag(Output i) : SV_Target
            {
                if (i.uv.y > 10) return SealMark(i.uv-float2(0,12),i.color);
                if (i.uv.y > 6) return Smoke(i.uv-float2(0,8),i.color);
                if (i.uv.y > 2)
                {
                    float2 q = i.uv-float2(0,4);
                    half r2 = dot(q,q);
                    half glow = saturate(exp2(-6*r2)-.016);
                    return half4((i.color.rgb*glow + 1.34h*glow*glow*glow)*i.color.a,0);
                }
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
