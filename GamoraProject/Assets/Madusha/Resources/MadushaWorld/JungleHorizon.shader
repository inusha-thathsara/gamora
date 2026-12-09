Shader "Gamora/Jungle Horizon"
{
    Properties { _Horizon ("Horizon", Color) = (0.2,0.3,0.27,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            half4 _Horizon;

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex.xyz);
                o.direction = vertex.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float elevation = normalize(i.direction).y;
                float overhead = smoothstep(0.02, 0.85, elevation);
                half3 canopySky = _Horizon.rgb * half3(0.64, 0.83, 1.2);
                return half4(lerp(_Horizon.rgb, canopySky, overhead), 1);
            }
            ENDHLSL
        }
    }
}
