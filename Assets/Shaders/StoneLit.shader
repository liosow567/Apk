Shader "Huilang/StoneLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.9, 0.8, 0.65, 1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.08
        _GildStrength ("Gild Edge Strength", Range(0,1)) = 0.18
        _GildColor ("Gild Color", Color) = (0.85, 0.66, 0.37, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 viewDir : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Smoothness;
                float _GildStrength;
                float4 _GildColor;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings o;
                VertexPositionInputs posI = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmI = GetVertexNormalInputs(IN.normalOS);
                o.positionCS = posI.positionCS;
                o.positionWS = posI.positionWS;
                o.normalWS = nrmI.normalWS;
                o.viewDir = GetWorldSpaceViewDir(posI.positionWS);
                o.shadowCoord = GetShadowCoord(posI);
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDir);
                Light light = GetMainLight(IN.shadowCoord);

                // 强方向光 + 大面积柔和阴影：光是唯一的描边笔
                float ndl = saturate(dot(N, light.direction));
                float shadow = light.shadowAttenuation;
                float diffuse = ndl * shadow;

                // 半球环境光：天暖地暗，制造柔和过渡（靠明暗界定结构）
                float3 sky = float3(1.0, 0.92, 0.78);
                float3 ground = float3(0.42, 0.32, 0.24);
                float hemi = N.y * 0.5 + 0.5;
                float3 ambient = lerp(ground, sky, hemi) * 0.55;

                float3 color = _BaseColor.rgb * (ambient + light.color * diffuse * 0.9);

                // 边缘褪色描金：视角掠射角处泛暖金，像旧时光的浮雕
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);
                color = lerp(color, _GildColor.rgb, fresnel * _GildStrength);

                // 微弱高光（陶土石的细腻质感）
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), lerp(8, 48, _Smoothness)) * shadow * 0.25;
                color += spec * light.color;

                return half4(color, 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS:POSITION; };
            struct V { float4 positionCS:SV_POSITION; };
            V vert(A i){ V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 frag(V i):SV_Target{ return 0; }
            ENDHLSL
        }
    }
}
