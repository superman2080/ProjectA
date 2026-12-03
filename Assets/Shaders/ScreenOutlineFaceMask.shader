// 화면 외곽선(AnimeScreenOutline)이 얼굴 안쪽에 선을 긋지 않게 얼굴 픽셀에 스텐실 비트만 남긴다(docs/ScreenOutline).
// 색 · 깊이를 쓰지 않는다 — 이미 그려진 얼굴과 깊이가 같은 픽셀만(ZTest LEqual) 표시한다.
// ScreenOutlineFaceMask(C#)가 VRM 인물의 Head 렌더러에 이 재질을 한 장 덧붙인다(마지막 서브메시를 한 번 더 그린다).
Shader "Hidden/ScreenOutlineFaceMask"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+50" }

        Pass
        {
            Name "FaceMask"
            Tags { "LightMode" = "UniversalForward" }

            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Cull Off

            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
