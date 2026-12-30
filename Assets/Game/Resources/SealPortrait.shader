Shader "Naruto/SealPortrait"
{
    Properties { _MainTex ("Portrait", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half3 _Tint;
            float _Phase, _Visibility;

            half4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                // Slanted ink borders, broken by short, tapered speed lines.
                float2 p = float2(uv.x * 1.778, uv.y - .50 - .065 * (uv.x - .5));
                float edge = min(.443 - abs(p.y), 1.57 - p.x + p.y * .42);
                float row = floor(uv.y * 144);
                float noise = frac(sin(row * 17.37) * 457.13);
                edge += (noise - .5) * .016;
                half4 hero = tex2D(_MainTex, uv);
                float side = smoothstep(.30, .83, abs(p.x - .80));
                float streak = pow(saturate(noise + .12 * sin(row + _Phase * 31)), 8) * side;
                half3 paper = half3(.012,.018,.043) + _Tint * (.27 - .23 * side + .68 * streak);
                half3 col = lerp(paper, hero.rgb, hero.a);
                col += _Tint * (.13 * side + .46 * streak);
                half3 stroke = lerp(half3(.006,.008,.02), lerp(_Tint, 1, .48), smoothstep(.008,.016,edge));
                col = lerp(stroke, col, smoothstep(.022, .030, edge));
                return half4(col, _Visibility * smoothstep(0,.006,edge));
            }
            ENDCG
        }
    }
}
