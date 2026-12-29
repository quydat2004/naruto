Shader "Leaf/StreetShade"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Offset -1,-1
            ZWrite Off
            Blend DstColor Zero
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 p : SV_POSITION; half2 uv : TEXCOORD0; half fade : TEXCOORD1; };
            Output vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Output o;
                float3 world=TransformObjectToWorld(i.p);
                o.p=TransformWorldToHClip(world);
                o.uv=i.p.xz;
                o.fade=1-smoothstep(24,42,distance(_WorldSpaceCameraPos,world));
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                half a=saturate(1-dot(i.uv,i.uv));
                return half4(1-half3(.46h,.37h,.26h)*a*a*i.fade,1);
            }
            ENDHLSL
        }
    }
}
