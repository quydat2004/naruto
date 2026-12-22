Shader "Naruto/FogOfWarMapUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("World Map Base", 2D) = "white" {}
        _FogTex ("Fog Of War R8", 2D) = "black" {}
        _FogColor ("Unexplored Mist Color", Color) = (0.07, 0.09, 0.14, 1.0)
        _EdgeGlowColor ("Reveal Edge Ink Tint", Color) = (0.85, 0.72, 0.45, 1.0)
        _UVRect ("Viewport UV Rect (minU, minV, sizeU, sizeV)", Vector) = (0, 0, 1, 1)
        _CircularMask ("Circular Minimap Mask (0=Rect, 1=Circle)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_FogTex);  SAMPLER(sampler_FogTex);

            CBUFFER_START(UnityPerMaterial)
                half4  _FogColor;
                half4  _EdgeGlowColor;
                float4 _UVRect;
                half   _CircularMask;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 localUV    : TEXCOORD0;
                float2 mapUV      : TEXCOORD1;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.localUV = IN.uv;
                OUT.mapUV = _UVRect.xy + IN.uv * _UVRect.zw;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half alpha = IN.color.a;
                if (_CircularMask > 0.5h)
                {
                    float d = length(IN.localUV - float2(0.5, 0.5)) * 2.0;
                    alpha *= smoothstep(1.0, 0.96, d);
                    if (alpha < 0.005h) discard;
                }

                // Clamp outside [0..1] map edges to dark sea mist
                bool inBounds = IN.mapUV.x >= 0.0 && IN.mapUV.x <= 1.0 && IN.mapUV.y >= 0.0 && IN.mapUV.y <= 1.0;
                float2 cuv = saturate(IN.mapUV);
                half3 mapCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cuv).rgb;
                half reveal = inBounds ? SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, cuv).r : 0.0h;

                // Subtle animated anime parchment cloud swirl in unexplored mist
                float w1 = sin(cuv.x * 26.0 + _Time.y * 0.22 + cos(cuv.y * 22.0));
                float w2 = cos(cuv.y * 31.0 - _Time.y * 0.17 + sin(cuv.x * 19.0));
                half3 mistCol = _FogColor.rgb + half3(0.025h, 0.032h, 0.048h) * saturate((w1 + w2) * 0.25 + 0.5);

                // Soft feathered edge transition (never blocky!)
                half smoothReveal = smoothstep(0.08h, 0.92h, reveal);
                half edgeRim = sin(smoothReveal * 3.14159h) * 0.22h;

                half3 col = lerp(mistCol, mapCol, smoothReveal);
                col = lerp(col, _EdgeGlowColor.rgb, edgeRim);

                return half4(col * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
