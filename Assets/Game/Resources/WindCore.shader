Shader "Naruto/WindCore"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 radial : TEXCOORD1;
            };
            Varyings Vert(float3 p : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.radial = TransformObjectToWorldDir(p);
                return o;
            }

            // Thin streams travel on the sphere. Filtering widens their edges at distance.
            float current(float phase, float width)
            {
                float w = max(fwidth(phase), 0.015);
                float d = abs(frac(phase + 0.5) - 0.5);
                return (1 - smoothstep(width - w * 0.55, width + w * 0.55, d))
                    * saturate(width * 2.0 / w);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.radial);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float facing = saturate(dot(n, v));
                float t = _Time.y;
                float2 q = mul((float3x3)UNITY_MATRIX_V, n).xy;
                float r = length(q);
                float phase = atan2(q.y, q.x + 1e-6) * 0.15915494;
                float twist = phase * 3 + r * 2.4 - t * 1.85;
                float curl = current(twist + 0.13*sin(twist*6.28318 + t*3), 0.086);
                float strands = current(5*phase - r*3.8 + t*2.1, 0.032);
                float band = dot(n, float3(0.55,0.72,-0.42));
                float crossFlow = current(band*3.1 + sin(3*n.z-t*4)*0.38 + t*1.5, 0.05);
                half3 col = lerp(half3(.003,.026,.44), half3(.008,.36,1.18), facing*facing);
                // Deeper gaps between streams preserve the spin when bloom is on.
                float lane = sin(6.28318*twist);
                col *= .81 + .19*lane;
                col += half3(.37,1.28,1.75) * (curl + .65*strands + .72*crossFlow) * smoothstep(.08,.27,r);
                col += half3(.21,1.14,1.75) * (1 - smoothstep(.016,.09,abs(r-.88)));
                col += half3(2.1,2.8,3.2) * exp2(-r*r*34);
                half opacity = .97h - .21h * smoothstep(.92,1.0,r);
                return half4(col * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
