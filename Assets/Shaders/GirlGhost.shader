Shader "Huilang/GirlGhost"
{
    Properties
    {
        _BaseColor ("Ghost Color", Color) = (1, 0.95, 0.86, 0.45)
        _GlowColor ("Edge Glow", Color) = (1, 0.9, 0.7, 1)
        _GlowPower ("Glow Power", Range(0.5, 6)) = 2.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "GhostForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct V
            {
                float4 positionCS:SV_POSITION;
                float3 normalWS:TEXCOORD0;
                float3 viewDir:TEXCOORD1;
            };
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _GlowColor;
                float _GlowPower;
            CBUFFER_END
            V vert(A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewDir = GetWorldSpaceViewDir(p.positionWS);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(i.viewDir);
                // 边缘泛光（Fresnel）：未显影的半透明质感
                float rim = pow(1.0 - saturate(dot(N, V)), _GlowPower);
                float3 col = _BaseColor.rgb + _GlowColor.rgb * rim * 1.4;
                float alpha = _BaseColor.a + rim * 0.4;
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
