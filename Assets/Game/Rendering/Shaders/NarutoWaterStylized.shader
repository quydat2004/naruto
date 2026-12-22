Shader "Naruto/WaterStylized"
{
    Properties
    {
        _ShallowColor ("Shallow Anime Cyan", Color) = (0.20, 0.72, 0.86, 0.88)
        _DeepColor ("Deep Ocean Blue", Color) = (0.08, 0.32, 0.56, 0.94)
        _FoamColor ("Sparkle Foam", Color) = (0.90, 0.98, 1.00, 1.0)
        _WaveSpeed ("Wave Speed", Range(0.1, 4.0)) = 1.25
        _WaveScale ("Wave Scale", Range(0.02, 1.0)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "StylizedWater"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half _WaveSpeed;
                half _WaveScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float w = sin(posWS.x * _WaveScale + _Time.y * _WaveSpeed) * cos(posWS.z * _WaveScale * 0.9 - _Time.y * _WaveSpeed * 0.8);
                posWS.y += w * 0.08;
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.positionWS.xz * _WaveScale;
                float r1 = sin(uv.x * 2.4 + _Time.y * _WaveSpeed * 1.4 + sin(uv.y * 1.8));
                float r2 = cos(uv.y * 2.9 - _Time.y * _WaveSpeed * 1.1 + cos(uv.x * 1.5));
                float caustic = saturate((r1 + r2) * 0.5);

                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half3 N = normalize(IN.normalWS + half3(r1 * 0.08, 0, r2 * 0.08));
                half fresnel = pow(1.0h - saturate(dot(N, V)), 2.5h);

                Light mainLight = GetMainLight();
                half3 H = normalize(normalize(mainLight.direction) + V);
                half spec = smoothstep(0.96h, 0.99h, saturate(dot(N, H))) * 0.85h;

                half3 baseCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(fresnel * 0.75h + caustic * 0.35h));
                baseCol = lerp(baseCol, baseCol * IN.color.rgb * 1.35h, 0.35h);
                half foam = smoothstep(0.76h, 0.90h, caustic) * 0.42h;
                half3 finalCol = lerp(baseCol, _FoamColor.rgb, foam) + mainLight.color * spec;
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, lerp(_DeepColor.a, 0.95h, foam + fresnel * 0.3h));
            }
            ENDHLSL
        }
    }
}
