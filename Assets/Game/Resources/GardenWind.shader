Shader "Leaf/GardenWind"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Garden"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Rendering/Shaders/VillageAtmosphere.hlsl"
            float4 _PlayerWorldPos;
            struct Input
            {
                float3 p : POSITION;
                half3 n : NORMAL;
                half4 c : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                half4 albedoFlex : COLOR;
                float3 world : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 canopy : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Output vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Output o;
                float3 p = TransformObjectToWorld(i.p);
                // Attach painterly leaf mottling to unbent canopy coordinates so wind glides cleanly.
                half isCanopy = abs(i.c.a - .43h) < .006h ? 1.0h : 0.0h;
                half isPetal  = i.c.a > .99h ? 1.0h : 0.0h;
                o.canopy = float4(p, isCanopy);
                if (isPetal > .5h)
                {
                    float seed = i.n.x + dot(TransformObjectToWorld(float3(0,0,0)).xz, float2(.083, .139));
                    float fall = frac(seed + _Time.y * .157);
                    float flutter = seed * 45 + fall * 15;
                    p += float3(.58 * sin(flutter) + fall, -4.32 * fall, .32 * cos(flutter) + fall * .46);
                    i.n = half3(0, 1, 0);
                }
                float phase = dot(p.xz, float2(.59, .28)) - _Time.y * 1.84;
                float gust = sin(phase) + .34 * sin(phase * 2.7 + p.y * 2.3);
                float3 delta = p - _PlayerWorldPos.xyz;
                float brush = saturate(1.0 - dot(delta, delta));
                p.xz += (float2(.083, .035) * gust + delta.xz * brush * .65) * i.c.a;
                UNITY_BRANCH if (_CastWave.w > .001)
                {
                    float2 radial = p.xz - _CastWave.xy;
                    float dist = length(radial);
                    float crest = saturate(1 - abs(dist - _CastWave.z)*.83);
                    float gustForce = crest*crest * _CastWave.w * i.c.a *
                        saturate(1-abs(p.y - _CastOrigin.y)*.19);
                    p.xz += radial / max(dist,.25) * gustForce * .51;
                    p.y += gustForce * (isPetal * .72 - .09);
                }
                o.world = p;
                o.pos = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(i.n);
                o.albedoFlex = half4(i.c.rgb, i.c.a);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            // Staggered brush marks in unbent coordinates. Fade each octave
            // when a pixel covers most of a leaf so distant trees stay calm.
            half Leaves(float2 uv)
            {
                float pixel = max(fwidth(uv.x),fwidth(uv.y));
                uv.x += .5*floor(uv.y);
                float2 cell = floor(uv);
                float3 h = frac(float3(cell.xyx)*float3(.1031,.1030,.0973));
                h += dot(h,h.yzx + 33.33);
                float2 rand = frac((h.xx+h.yz)*h.zy);
                float2 d = frac(uv) - .5 + .28*(rand-.5);
                d.y += d.x*(rand.x-.5);
                float shape = dot(d*d,float2(4.3,9.1));
                float aa = clamp(pixel*2.2,.09,.65);
                return (1-smoothstep(.72-aa,.72+aa,shape))*(rand.y-.42)*
                    (1-smoothstep(.18,.65,pixel));
            }

            half4 frag(Output i) : SV_Target
            {
                // True per-pixel Genshin Impact painterly foliage shading (eliminates low-poly vertex faceting!)
                half3 N = normalize(i.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 L = sun.direction;

                half shadow = lerp(sun.shadowAttenuation, 1.0h, GetMainLightShadowFade(i.world));
                half cloud = VillageCloud(i.world, L);
                half3 sunCol = VillageSun(cloud) * sun.color;

                half ndl = dot(N, L);
                half isFoliage = step(0.25h, i.albedoFlex.a);
                // Soft spherical-normal 2-tier anime cel ramp (luminous pastel shade -> warm sunlit crown!)
                half cel = smoothstep(-0.26h, 0.36h, ndl) * lerp(0.32h, 1.0h, shadow);
                half deepShade = smoothstep(-0.62h, 0.05h, ndl);
                half bounce = saturate(N.y * 0.50h + 0.52h);

                half3 baseCol = i.albedoFlex.rgb * lerp(0.80h, 1.10h, bounce);
                // Species-aware Genshin shadow harmony (warm rose-lavender core on Sakura blossoms, cool teal-emerald on oaks!)
                half isSakura = saturate((baseCol.r - baseCol.g) * 2.2h);
                half3 oakShadow = lerp(half3(0.32h, 0.45h, 0.56h), half3(0.50h, 0.66h, 0.78h), deepShade);
                half3 sakuraShadow = lerp(half3(0.48h, 0.36h, 0.62h), half3(0.70h, 0.56h, 0.80h), deepShade);
                half3 coolShadow = lerp(oakShadow, sakuraShadow, isSakura * isFoliage);
                half3 warmLit    = lerp(half3(1.07h, 1.03h, 0.88h), half3(1.10h, 1.01h, 0.95h), isSakura);
                half3 shadeRamp  = lerp(coolShadow, warmLit, cel);

                // Warm sunlit terminator glow along light/shadow wrap (signature Ghibli/Genshin vibrancy!)
                half term = cel * (1.0h - cel) * 4.0h * isFoliage;
                shadeRamp += lerp(half3(0.18h, 0.11h, 0.03h), half3(0.20h, 0.08h, 0.12h), isSakura) * term;

                half3 color = baseCol * (half3(0.22h, 0.27h, 0.39h) + sunCol * shadeRamp * 0.96h);

                UNITY_BRANCH if (i.canopy.w > 0.5)
                {
                    // Blend the three planes so leaves on the sides of a
                    // crown do not stretch into stripes at grazing angles.
                    float3 p = i.canopy.xyz;
                    float3 weights = abs(cross(ddx(p),ddy(p)));
                    weights /= max(dot(weights,float3(1,1,1)),1e-9);
                    float3 marks = float3(Leaves(p.zy*4.8),Leaves(p.xz*4.2),Leaves(p.xy*5.2));
                    half fleck = 1.32h * dot(weights,marks);
                    color *= 1 + .48h * fleck;
                    color += max(0.h,fleck) * lerp(half3(.13,.20,.035),half3(.42,.18,.18),isSakura)
                        * (.32h+.68h*cel);
                }

                // True Backlit Subsurface Leaf Translucency + Sunlit Golden/Rose Rim on leaves/blossoms!
                if (isFoliage > 0.5h)
                {
                    half backLit = pow(saturate(dot(-L, V)), 2.8h) * (0.30h + 0.70h * shadow) * (1.0h - cloud * 0.6h);
                    half rim = pow(1.0h - saturate(abs(dot(N, V))), 2.5h) * saturate(ndl + 0.46h) * shadow;
                    half3 sssTint = lerp(half3(1.08h, 0.98h, 0.54h), half3(1.18h, 0.82h, 0.96h), isSakura);
                    color += baseCol * sssTint * sunCol * (backLit * 0.48h + rim * 0.28h);
                }

                return half4(VillageAir(color, i.world, i.fog), 1.0h);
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
                OUT.positionCS = TransformWorldToHClip(TransformObjectToWorld(IN.positionOS.xyz));
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
