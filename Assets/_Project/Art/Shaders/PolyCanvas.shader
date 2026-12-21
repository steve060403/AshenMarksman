// PolyCanvas 전용: 정점 색만 쓰는 투명 셰이더.
// 스프라이트 셰이더는 렌더러별 스프라이트 색(unity_SpriteColor 등)을 곱하는데, MeshRenderer는 이 값을 채우지 않아
// 앞서 그린 스프라이트의 값(연기의 낮은 알파 등)이 남아 메시가 안 보일 수 있다. 그래서 정점 색만 쓴다.
Shader "Ashen/PolyCanvas"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS);
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
