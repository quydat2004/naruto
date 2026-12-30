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

            half4 Current(float2 uv, half4 col)
            {
                // A sharp leading edge, translucent body and two broken filaments.
                float u = uv.y;
                float x = uv.x;
                float t = _Time.y * 8;
                float ripple = .055*sin(u*18-t) + .026*sin(41*u+t);
                float aa = clamp(fwidth(x)*.56,.012,.29);
                float edge = x - .60 - ripple;
                half blade = 1-smoothstep(.064-aa,.064+aa,abs(edge));
                half body = smoothstep(-.86,.58,x) * (1-smoothstep(.63-aa,.68+aa,x-ripple));
                float threads = min(abs(x+.52+ripple*2), abs(x-.11+sin(11*u-t)*.13));
                half streak = (1-smoothstep(.025-aa,.025+aa,threads))
                          * smoothstep(-.35,.35,sin(24*u-t+x*6));
                half halo = exp2(-abs(edge)*6) * (1-smoothstep(.76,1,x));
                half alpha = col.a * saturate(body*.68 + blade + streak*.8);
                half3 color = col.rgb * (body*.72 + streak + halo*.61)
                            + half3(1.6,1.64,1.68) * (blade + streak*.45);
                return half4(color*col.a,alpha);
            }

            half4 Danger(float2 q, float progress)
            {
                float r = length(q);
                float aa = clamp(fwidth(r),.002,.07);
                float theta = atan2(q.y,q.x+.00001);
                float front = abs(r - lerp(.07,.985,progress));
                half wave = 1-smoothstep(.008-aa,.008+aa,front);
                half rim = 1-smoothstep(.012-aa,.012+aa,abs(r-.981));
                float spoke = abs(sin(16*theta));
                half teeth = (1-smoothstep(.18,.26,spoke)) * smoothstep(.9,.96,r);
                half inside = 1-smoothstep(1-aa,1,r);
                half heat = saturate(wave+rim+teeth);
                half a = inside * saturate(.105 + .14*progress + heat*.8);
                half3 c = lerp(half3(.53,.006,.022),half3(1.95,.18,.047),heat);
                c += half3(.53,.37,.1)*wave;
                return half4(c*a,a);
            }

            // Uneven rotating lobes, with nested hot and dark regions. Keep a
            // solid silhouette in daylight, including on the black fire variant.
            half4 Ember(float2 q, half4 col, bool dark)
            {
                float r = length(q);
                float a = atan2(q.y,q.x+.00001);
                float t = _Time.y*9;
                float curl = a + 1.7*r + .16*sin(a*3-t);
                float d = r + .085*sin(5*curl-t) + .05*sin(9*curl+t) + .029*cos(15*a-t);
                float aa = clamp(fwidth(d)*.6,.006,.065);
                half mask = 1-smoothstep(.78-aa,.78+aa,d);
                half heat = 1-smoothstep(.63-aa,.63+aa,d);
                half core = 1-smoothstep(.38-aa,.38+aa,d+.1*sin(a*3+t));
                half contour = 1-smoothstep(.026-aa,.026+aa,abs(d-.71));
                half3 fire = lerp(col.rgb*.35,half3(1.65,.22,.018),heat);
                fire = lerp(fire,half3(1.82,.86,.055),1-smoothstep(.51-aa,.51+aa,d));
                fire = lerp(fire,half3(2,1.86,.8),core);
                if (dark) fire = lerp(col.rgb,half3(.012,.002,.031),heat);
                fire += col.rgb*contour*1.5;
                half glow = saturate(1-r)*.56;
                return half4(col.a*(fire*mask+col.rgb*glow),mask*col.a);
            }

            half4 Pulse(float2 q, half4 col)
            {
                float r = length(q);
                float aa = clamp(fwidth(r),.001,.045);
                float a = atan2(q.y,q.x+.00001);
                float swirl = a*6 + _Time.y*5 + 12*r;
                float w = .044 + .026*sin(swirl) + .011*sin(3*swirl);
                float d = r-.974;
                half rim = 1-smoothstep(.006-aa,.006+aa,abs(d));
                half lace = (1-smoothstep(.004-aa,.004+aa,abs(d+1.8*w))) * saturate(sin(swirl));
                half bank = smoothstep(-w*3,0,d)*(1-smoothstep(-aa,aa,d));
                half fade = 1-smoothstep(.98,1,r);
                half3 c = col.rgb * (bank*.77 + exp2(-abs(d)*40)*.58) + half3(1.45,1.65,1.76)*(rim+lace*.84);
                return half4(c*col.a*fade, saturate(.62*bank+rim+lace)*col.a*fade);
            }

            half4 BlackFlame(float2 q, half4 col)
            {
                float y = q.y*.5+.5;
                float phase = y*10 - _Time.y*10;
                float x = q.x + (.04+.18*y)*sin(phase) + .06*sin(2.3*phase);
                float width = .64*(1-y)*(.83+.15*sin(phase*1.5));
                float d = abs(x)-width;
                d = min(d, abs(x+.54-.55*y) - max(0,.16-y*.28) + max(0,y-.62));
                d = min(d, abs(x-.43+.31*y) - max(0,.17-y*.23) + max(0,y-.72));
                float aa = clamp(fwidth(d),.008,.1);
                half mask = (1-smoothstep(-aa,aa,d)) * smoothstep(0,.07,y) * (1-smoothstep(.91,1,y));
                half edge = smoothstep(-.095,0,d);
                half3 c = lerp(half3(.007,.002,.019),col.rgb*1.64,edge);
                half glow = exp2(-abs(d)*14) * (1-y)*.28;
                return half4(col.a*(mask*c+col.rgb*glow),mask*col.a);
            }

            half4 Sand(float2 q, half4 col)
            {
                float2 grain = floor(q * float2(18,167));
                float3 h = frac(grain.xyx*float3(.1031,.1030,.0973));
                h += dot(h,h.yzx+33.33);
                float n = frac((h.x+h.y)*h.z);
                float d = abs(q.x) + .14*n;
                half3 c = col.rgb * (.24+.22*n+.57*smoothstep(-.22,.1,q.x));
                c += half3(.32,.18,.07)*smoothstep(.5,.8,q.x);
                half a = col.a*(1-smoothstep(.76,1,d));
                return half4(c*a,a);
            }

            half4 Frag(Output i) : SV_Target
            {
                if (i.uv.y > 42) return Sand(i.uv-float2(0,44),i.color);
                if (i.uv.y > 38) return BlackFlame(i.uv-float2(0,40),i.color);
                if (i.uv.y > 34)
                {
                    float2 q = i.uv-float2(0,36);
                    half pool = saturate(exp2(-6*dot(q,q))-.016) * i.color.a;
                    return half4(i.color.rgb*i.color.rgb*pool, pool*.39);
                }
                if (i.uv.y > 30) return Pulse(i.uv-float2(0,32),i.color);
                if (i.uv.y > 22)
                {
                    bool dark = i.uv.y > 26;
                    return Ember(i.uv-float2(0,dark ? 28 : 24),i.color,dark);
                }
                if (i.uv.y > 18) return Danger(i.uv-float2(0,20),i.color.r);
                if (i.uv.y > 14) return Current(i.uv-float2(0,16),i.color);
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
