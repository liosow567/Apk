Shader "Huilang/LightBridge"
{
    Properties
    {
        _Color ("Glow Color", Color) = (1, 0.88, 0.6, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" }
        Pass
        {
            Name "Bridge"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END
            V vert(A i){ V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                // 桥面中间亮、两端柔化，像一束浮现的光
                float edge = smoothstep(0, 0.18, i.uv.x) * smoothstep(1, 0.82, i.uv.x);
                float band = 0.55 + 0.45 * sin(i.uv.y * 3.14159);
                return half4(_Color.rgb * (0.8 + band * 0.6), _Color.a * band);
            }
            ENDHLSL
        }
    }
}
