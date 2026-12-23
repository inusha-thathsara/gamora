Shader "Gamora/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GamoraSky.hlsl"
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            V Vert(float4 positionOS : POSITION) { V o; o.positionCS = TransformObjectToHClip(positionOS.xyz); o.dir = positionOS.xyz; return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 c = d.y >= 0 ? GamoraSky(d, 1, 0) : _SkyHorizon * lerp(1.0, 0.55, saturate(-d.y * 3.0));
                return half4(max(c, 0), 1);
            }
            ENDHLSL
        }
    }
}
