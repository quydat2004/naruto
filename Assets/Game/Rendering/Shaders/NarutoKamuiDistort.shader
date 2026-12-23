Shader "Naruto/KamuiDistort"
{
    Properties
    {
        [HDR] _InnerColor ("Spiral Crimson Core", Color) = (0.95, 0.16, 0.28, 1.0)
        [HDR] _OuterColor ("Void Indigo Rim", Color) = (0.24, 0.10, 0.56, 1.0)
        _SwirlSpeed ("Swirl Speed", Float) = 6.5
        _Alpha ("Opacity", Range(0, 1)) = 0.88
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" "IgnoreProjector"="True" }
        Pass
        {
            Name "KamuiVortex"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _InnerColor;
                half4 _OuterColor;
                half  _SwirlSpeed;
                half  _Alpha;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) discard;

                float ang = atan2(p.y, p.x);
                // Logarithmic spatial spiral twist (iconic Mangekyo Kamui warp without blocking whole screen!)
                float twist = ang + (4.5 / (r + 0.22)) - _Time.y * _SwirlSpeed;
                float arms = 0.5 + 0.5 * sin(twist * 3.0);
                float rings = 0.5 + 0.5 * sin(r * 18.0 - _Time.y * (_SwirlSpeed * 1.6));

                float coreHole = smoothstep(0.0, 0.24, r);
                float outerFade = 1.0 - smoothstep(0.62, 1.0, r);
                float energy = saturate(arms * 0.65 + rings * 0.45);

                half3 voidCol = half3(0.03h, 0.02h, 0.08h);
                half3 spiralCol = lerp(_OuterColor.rgb, _InnerColor.rgb, saturate((1.0 - r) * 1.15) * energy);
                half3 finalCol = lerp(voidCol, spiralCol, coreHole * (0.45 + 0.55 * energy));
                half alpha = saturate(outerFade * (0.45 + 0.55 * energy) * _Alpha * IN.color.a);
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
}
