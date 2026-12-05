// 화면 알베도 - 불투명 물체의 텍스처 색만 그린다(조명 없음). SceneAlbedoFeature가
// overrideShader로 쓴다 - 원래 머티리얼의 속성을 이름으로 그대로 받는다.
// 툰 단색화(AnimeToonPosterize)가 화면 색을 이것으로 나눠 '빛'만 단계로 자른다.
//
// 셰이더마다 텍스처 이름이 달라 경로를 고른다. 판별은 그 셰이더에만 있고 늘 0보다 큰 속성으로 한다 -
// 원래 셰이더에 없는 속성은 0으로 온다(이 셰이더의 Properties 기본값이 아니다). 그리고 머티리얼에는
// 셰이더를 갈아 끼우기 전 속성이 남아 있어(예: TSP에 옛 _BaseColor) 흔한 이름은 맨 뒤에 본다.
// 알파 0 = 알베도 없음 -> 툰 단색화가 예전처럼 화면 밝기를 자른다(인물 MToon · 모르는 셰이더).
Shader "Hidden/SceneAlbedo"
{
    Properties
    {
        _BaseMap ("", 2D) = "white" {}
        _BaseColor ("", Color) = (0, 0, 0, 0)
        _Cutoff ("", Float) = 0.5
        _AlphaClip ("", Float) = 0
        _TextureSample1 ("", 2D) = "white" {}
        _AlphaCutoff ("", Float) = 0
        _BaseColor_Step ("", Float) = 0
        _ShadingToonyFactor ("", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SceneAlbedo"
            // 카메라 깊이에 맞는 면만 쓴다 - 화면에 보이는 그 물체의 알베도만 남는다.
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TextureSample1); SAMPLER(sampler_TextureSample1);
            // SRP 배처는 머티리얼 속성을 UnityPerMaterial로만 넘긴다 - 밖에 두면 기본값만 온다.
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _TextureSample1_ST;
                float4 _BaseColor;
                float _Cutoff;
                float _AlphaClip;
                float _AlphaCutoff;
                float _BaseColor_Step;
                float _ShadingToonyFactor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 인물(MToon10)은 자체 셀 셰이딩이라 건드리지 않는다.
                if (_ShadingToonyFactor > 0.0)
                    return 0;

                // TSP_CustomToon(Toon Suburban Pack) - _TextureSample1. Unity Toon Shader도 _AlphaCutoff가 있어
                // _BaseColor_Step(UTS 전용)으로 걸러 낸다.
                if (_BaseColor_Step <= 0.0 && _AlphaCutoff > 0.0)
                {
                    float3 tsp = SAMPLE_TEXTURE2D(_TextureSample1, sampler_TextureSample1,
                                 input.uv * _TextureSample1_ST.xy + _TextureSample1_ST.zw).rgb;
                    return half4(tsp, 1);
                }

                // URP Lit · Unity Toon Shader.
                if (_BaseColor.a > 0.0)
                {
                    float4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                               input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _BaseColor;
                    if (_AlphaClip > 0.5)
                        clip(c.a - _Cutoff);
                    return half4(c.rgb, 1);
                }

                return 0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
