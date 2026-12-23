Shader "Naruto/AnimeVFXAdditive"
{
    Properties
    {
        _BaseMap ("Mask Texture", 2D) = "white" {}
        [HDR] _Color ("Tint Color", Color) = (0.35, 0.85, 1.0, 1.0)
        _CoreColor ("Hot Core Color", Color) = (0.95, 0.99, 1.0, 1.0)
        _CoreBoost ("Core Blend", Range(0, 1)) = 0.55
        _ScrollUV ("UV Scroll (XY)", Vector) = (0, 0, 0, 0)
        _Intensity ("Intensity", Range(0, 3)) = 1.15
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Pass
        {
            Name "AnimeAdditive"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4  _Color;
                half4  _CoreColor;
                half   _CoreBoost;
                float4 _ScrollUV;
                half   _Intensity;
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
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv + _ScrollUV.xy * _Time.y;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half mask = tex.a * tex.r;
                half3 tint = _Color.rgb * IN.color.rgb;
                half3 col = lerp(tint, _CoreColor.rgb, pow(saturate(mask), 2.2h) * _CoreBoost) * _Intensity;
                // Soft tone-cap so additive layers stay jewel-like & never blow out into ugly flat white
                col = col / (1.0h + col * 0.25h);
                half alpha = saturate(mask * _Color.a * IN.color.a);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
