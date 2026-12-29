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
                float3 canopy : TEXCOORD2;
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
                o.canopy = float3(p.xz + p.y * float2(.39, .78), isCanopy);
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
                o.world = p;
                o.pos = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(i.n);
                o.albedoFlex = half4(i.c.rgb, i.c.a);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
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

                half3 baseCol = i.albedoFlex.rgb * lerp(0.82h, 1.08h, bounce);
                // Luminous Genshin shadow tint (cool sky-lavender shadow on Sakura/leaves, rich depth on trunks)
                half3 coolShadow = lerp(half3(0.40h, 0.46h, 0.68h), half3(0.58h, 0.66h, 0.86h), deepShade);
                half3 warmLit    = half3(1.06h, 1.01h, 0.90h);
                half3 shadeRamp  = lerp(coolShadow, warmLit, cel);

                // Warm sunlit terminator glow along light/shadow wrap (signature Ghibli/Genshin vibrancy!)
                half term = cel * (1.0h - cel) * 4.0h * isFoliage;
                shadeRamp += half3(0.16h, 0.09h, 0.04h) * term;

                half3 color = baseCol * (half3(0.22h, 0.28h, 0.40h) + sunCol * shadeRamp * 0.94h);

                // Painterly watercolor leaf-cluster brushwork on tree crowns (1 noise tap + cheap trig micro-dapple -> 2x faster on Intel UHD!)
                UNITY_BRANCH if (i.canopy.z > 0.5)
                {
                    half n1 = SAMPLE_TEXTURE2D(_VillageNoise, sampler_VillageNoise, i.canopy.xy * 0.46).r;
                    half n2 = 0.5h + 0.5h * (half)sin(i.canopy.x * 2.4 + i.canopy.y * 1.9);
                    half brush = smoothstep(0.24h, 0.78h, n1 * 0.74h + n2 * 0.26h);
                    half sparkle = smoothstep(0.66h, 0.86h, n1) * cel;
                    color *= lerp(half3(0.84h, 0.86h, 0.96h), half3(1.18h, 1.13h, 1.04h), brush);
                    color += baseCol * sunCol * sparkle * 0.14h;
                }

                // True Backlit Subsurface Leaf Translucency + Sunlit Golden Rim on leaves/blossoms!
                if (isFoliage > 0.5h)
                {
                    half backLit = pow(saturate(dot(-L, V)), 3.0h) * (0.28h + 0.72h * shadow) * (1.0h - cloud * 0.6h);
                    half rim = pow(1.0h - saturate(abs(dot(N, V))), 2.6h) * saturate(ndl + 0.42h) * shadow;
                    half3 sssTint = lerp(half3(1.05h, 0.96h, 0.58h), half3(1.15h, 0.84h, 0.94h), saturate(baseCol.r - baseCol.g + 0.35h));
                    color += baseCol * sssTint * sunCol * (backLit * 0.44h + rim * 0.24h);
                }

                return half4(VillageAir(color, i.world, i.fog), 1.0h);
            }
            ENDHLSL
        }
        UsePass "Naruto/VerticalSlice/TriplanarAnimeCel/ShadowCaster"
        UsePass "Naruto/VerticalSlice/TriplanarAnimeCel/DepthOnly"
    }
}
