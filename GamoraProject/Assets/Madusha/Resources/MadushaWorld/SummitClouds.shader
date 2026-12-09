Shader "Gamora/Summit Clouds"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
  Pass
  {
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0;};
   V vert(float4 p:POSITION){V o; o.world=TransformObjectToWorld(p.xyz); o.pos=TransformWorldToHClip(o.world); return o;}
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float noise(float2 p){
    float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   half4 frag(V i):SV_Target{
    float2 p=(i.world.xz+_Time.y*float2(.55,.19))*.035;
    float n=noise(p)*.57+noise(p*2.1)*.29+noise(p*4.3)*.14;
    float r=length(i.world.xz);
    half3 tint=lerp(unity_FogColor.rgb*.80,unity_FogColor.rgb*1.12+half3(.055,.066,.076),n);
    return half4(tint,smoothstep(30,57,r+n*8)*(1-smoothstep(240,420,r))*(.82+.18*n));
   }
   ENDHLSL
  }
 }
}
