Shader "Leaf/InkAndSun"
{
 Properties
 {
  [MainTexture] _BaseMap("Paint atlas",2D)="white"{}
  [MainColor] _BaseColor("Dye",Color)=(1,1,1,1)
  _Shade("Violet shadow",Color)=(.719,.651,.784,1)
  _Ink("Edge dye",Color)=(.36,.235,.36,1)
  _Stroke("Edge width in mm",Range(0,4))=1.56
  _Glow("Chakra",Range(0,2))=0
  _Street("Use map pigment",Float)=0
  _Seal("Byakugo",Float)=0
  _Energy("Technique light",Float)=0
  [Enum(UnityEngine.Rendering.CullMode)] _Cull("Face Cull",Float)=0
  [Enum(UnityEngine.Rendering.CullMode)] _ShadowCull("Shadow Cull",Float)=2
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
  CBUFFER_START(UnityPerMaterial)
  float4 _BaseMap_ST;
  half4 _BaseColor,_Shade,_Ink;
  half _Stroke,_Glow,_Street,_Seal,_Energy;
  CBUFFER_END
  struct App {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;half4 region:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct Inter {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 norm:TEXCOORD1;float2 uv:TEXCOORD2;half4 region:COLOR;float fog:TEXCOORD3;};
  Inter mainVert(App a) {
   UNITY_SETUP_INSTANCE_ID(a);
   Inter o; o.world=TransformObjectToWorld(a.vertex.xyz);
   o.pos=TransformWorldToHClip(o.world);o.norm=TransformObjectToWorldNormal(a.normal);
   o.uv=TRANSFORM_TEX(a.uv,_BaseMap);o.region=a.region;
   o.fog=ComputeFogFactor(o.pos.z);return o;
  }
  ENDHLSL
  Pass
  {
   Name "Contour"
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Front ZWrite On ZTest LEqual
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex outline
   #pragma fragment ink
   #pragma multi_compile_fog
   #pragma multi_compile _ _LEAF_OUTLINE_OFF
   Inter outline(App a) {
    Inter o=mainVert(a);
    #if defined(_LEAF_OUTLINE_OFF)
      o.pos=float4(0,0,0,0);
      return o;
    #endif
    if(_Stroke<.01){
      o.pos=float4(0,0,0,0);
      return o;
    }
    half strength=lerp(.18,1.0,step(.75,a.region.a))*(1-.51*a.region.g);
    o.world+=normalize(o.norm)*(.001*_Stroke*strength*clamp(o.pos.w*.43,.71,2.8));
    o.pos=TransformWorldToHClip(o.world);
    #if UNITY_REVERSED_Z
      o.pos.z-=.000034;
    #else
      o.pos.z+=.000034;
    #endif
    return o;
   }
   half4 ink(Inter i):SV_Target {
    clip(_Stroke-.01);clip(i.region.a-.22);
    half3 pigment=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
    half3 lineTone=lerp(_Ink.rgb*.12+pigment*half3(.14,.084,.127),pigment*half3(.45,.164,.163),saturate(i.region.r+i.region.g));
    return half4(MixFog(lineTone,i.fog),1);
   }
   ENDHLSL
  }
  Pass
  {
   Name "Pigment"
   Tags { "LightMode"="UniversalForward" }
   Cull [_Cull] ZWrite On ZTest LEqual
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex mainVert
   #pragma fragment shade
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_fog
   half4 shade(Inter i, FRONT_FACE_TYPE facing:FRONT_FACE_SEMANTIC):SV_Target {
    half3 n=normalize(i.norm)*IS_FRONT_VFACE(facing,1.0,-1.0);
    half3 view=GetWorldSpaceNormalizeViewDir(i.world);
    half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
    if(_Seal>.5 && all(floor(i.uv*8)==float2(1,7))){
       float2 local=(frac(i.uv*8)-.034)/.932;
       float2 jewel=(local-float2(.5,.657))/float2(.012,.041);
       float shape=abs(jewel.x)+abs(jewel.y);
       float aa=max(.021,fwidth(shape));
       if(abs(jewel.x)<1.9 && abs(jewel.y)<1.88){
          half3 baseSkin=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+float2(jewel.x>=0?.0044:-.0044,0)).rgb;
          half3 tint=lerp(half3(.082,.026,.193),half3(.372,.224,.58),saturate(.44-jewel.x)*saturate(jewel.y+.34));
          albedo=lerp(tint,baseSkin,smoothstep(1-aa,1+aa,shape));
       }
    }
    half4 tag=i.region*(1-_Street);
    albedo=lerp(albedo,max(i.region.rgb,half3(.008,.008,.008)),_Street);
    half hair=tag.r, skin=tag.g, metal=tag.b;
    half face=(1-step(.31,tag.a))*(1-_Street);
    Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
    half diffuse=dot(n,light.direction);
    half sh=light.shadowAttenuation;
    half t=diffuse*.79+.21+skin*.162;
    half key=smoothstep(.24,.292,t)*lerp(.18,1,sh);
    half sun=smoothstep(.754,.816,t)*sh;
    half3 dark=lerp(_Shade.rgb,half3(.84,.642,.594),skin);
    half3 amount=lerp(dark,half3(.96,.911,.942),key)+sun*half3(.14,.117,.077);
    half3 rgb=albedo*lerp(amount,1,face*.85);
    half3 sunColor=lerp(1.0,clamp(light.color,.21,1.28),.42);
    rgb*=sunColor;
    half edge=1-saturate(dot(view,n));
    half rim=smoothstep(.58,.92,edge)*saturate(diffuse+.43)*sh;
    half3 h=SafeNormalize(light.direction+view);
    half spec=saturate(dot(n,h));
    half shine=smoothstep(.918,.968,spec)*metal;
    half sheen=smoothstep(.72,.88,spec)*smoothstep(.39,.43,frac(i.uv.y*8))*(1-smoothstep(.53,.58,frac(i.uv.y*8)))*hair;
    rgb+=((.059+hair*.16)*rim+.194*shine+.135*sheen)*half3(1,.89,.73)*(1-face)*(1-_Street);
    rgb+=_Glow*(albedo*.42+half3(.184,.053,.012));
    if(_Energy>.5){
       half core=saturate(dot(n,view));
       half flow=sin(39*(i.world.x+i.world.y)+_Time.y*4);
       rgb=lerp(_BaseColor.rgb*half3(1,1.14,1.24),half3(.97,1,1),.17+.65*pow(core,6)+.12*flow);
    }
    if(_Street>.5){
     half d=saturate((distance(i.world,GetCameraPositionWS())-4)*.017);
     rgb=lerp(rgb,half3(.555,.702,.806),d*.74);
    }
    return half4(MixFog(rgb,i.fog),1);
   }
   ENDHLSL
  }
  Pass
  {
   Name "Cut shadow"
   Tags { "LightMode"="ShadowCaster" }
   ColorMask 0 ZWrite On ZTest LEqual Cull [_ShadowCull]
   HLSLPROGRAM
   #pragma vertex depth
   #pragma fragment shadowFrag
   float3 _LightDirection;
   float4 depth(App a):SV_POSITION {
    UNITY_SETUP_INSTANCE_ID(a);
    float3 p=TransformObjectToWorld(a.vertex.xyz);
    float3 n=TransformObjectToWorldNormal(a.normal);
    float4 c=TransformWorldToHClip(ApplyShadowBias(p,n,_LightDirection));
    #if UNITY_REVERSED_Z
      c.z=min(c.z,UNITY_NEAR_CLIP_VALUE*c.w);
    #else
      c.z=max(c.z,UNITY_NEAR_CLIP_VALUE*c.w);
    #endif
    return c;
   }
   half4 shadowFrag():SV_Target{return 0;}
   ENDHLSL
  }
  Pass
  {
   Name "Depth"
   Tags { "LightMode"="DepthOnly" }
   ColorMask 0 ZWrite On Cull [_Cull]
   HLSLPROGRAM
   #pragma vertex mainVert
   #pragma fragment zpass
   half4 zpass(Inter i):SV_Target{return 0;}
   ENDHLSL
  }
 }
 // Built-in editor preview until the showcase activates URP.
 SubShader
 {
  Tags { "RenderType"="Opaque" }
  Pass
  {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _BaseMap; float4 _BaseColor;float _Street;
   struct v {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;float4 c:COLOR;};
   v vert(appdata_full a){v o;o.pos=UnityObjectToClipPos(a.vertex);o.uv=a.texcoord;o.n=UnityObjectToWorldNormal(a.normal);o.c=a.color;return o;}
   float4 frag(v i):SV_Target{
    float3 c=lerp(tex2D(_BaseMap,i.uv).rgb*_BaseColor.rgb,i.c.rgb,_Street);
    return float4(c*(.69+.31*smoothstep(.13,.18,dot(normalize(i.n),float3(-.41,.71,-.55)))),1);
   }
   ENDCG
  }
 }
}