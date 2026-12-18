Shader "Huilang/VertexLit"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.1
        _GildColor ("Faded Gild (edge)", Color) = (0.88, 0.72, 0.44, 1)
        _GildStrength ("Gild Strength", Range(0,1)) = 0.22
        _RimColor ("Rim Light", Color) = (1.0, 0.93, 0.82, 1)
        _AmbSky ("Ambient Sky", Color) = (1.0, 0.95, 0.84, 1)
        _AmbGround ("Ambient Ground", Color) = (0.46, 0.34, 0.26, 1)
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;   // 顶点色（预生成模型编码的明暗+描金）
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDir    : TEXCOORD1;
                float4 shadowCoord: TEXCOORD2;
                float4 color      : TEXCOORD3;
            };
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Smoothness;
                float4 _GildColor;
                float _GildStrength;
                float4 _RimColor;
                float4 _AmbSky;
                float4 _AmbGround;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings o;
                VertexPositionInputs posI = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmI = GetVertexNormalInputs(IN.normalOS);
                o.positionCS = posI.positionCS;
                o.normalWS = nrmI.normalWS;
                o.viewDir = GetWorldSpaceViewDir(posI.positionWS);
                o.shadowCoord = GetShadowCoord(posI);
                o.color = IN.color;
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDir);
                Light light = GetMainLight(IN.shadowCoord);

                float ndl = saturate(dot(N, light.direction));
                float diffuse = ndl * light.shadowAttenuation;

                // 顶点色已包含面级明暗与褪色描金，这里只做轻微补光
                // 环境色由章节设定（暖章/冷章/灰烬章各不同），避免硬编码暖色污染冷色板
                float3 base = IN.color.rgb * _Tint.rgb;
                float3 ambient = lerp(_AmbGround.rgb, _AmbSky.rgb, N.y*0.5+0.5) * 0.72;
                float3 color = base * (ambient + light.color * diffuse * 0.55);

                // 细腻高光（石材/织物的低强度质感）
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N,H)), lerp(8,40,_Smoothness)) * light.shadowAttenuation * 0.16;
                color += spec * light.color;

                // 褪色描金：掠射角泛暖金，像旧时光的浮雕（策划书·结构件美术）
                // 与轮廓光共用 nvDot，改用 max 限幅而非直接相加，避免边缘叠加发白
                float nvDot = saturate(dot(N, V));
                float fres = pow(1.0 - nvDot, 3.0);
                color = lerp(color, _GildColor.rgb, saturate(fres * _GildStrength));

                // 边缘轮廓提亮：仅在背光侧、且比描金更窄的掠射带（高幂次），
                // 取 max 融入而非叠加，守住"靠明暗界定边界"的克制感
                float rim = pow(1.0 - nvDot, 6.0) * saturate(-dot(N, light.direction)) * 0.20;
                color = lerp(color, _RimColor.rgb, saturate(rim));

                return half4(saturate(color), 1.0);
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
