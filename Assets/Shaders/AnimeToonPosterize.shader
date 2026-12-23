// 툰 단색화 - 이미 계산된 화면의 밝기를 N단계로 잘라 그라데이션을 계단으로 만든다.
// FullScreenPassRendererFeature(URP 내장)가 찍는다 - PC는 BeforeRenderingPostProcessing(톤매핑 앞).
// 톤매핑이 끝난 화면을 텍스처 색으로 나누면 나눗셈이 안 맞아 빛 값에 텍스처 얼룩이 섞인다.
//
// 조명을 다시 계산하지 않는다. 그래서 포인트 라이트 12개도, 베이크 GI도, 에셋팩 셰이더도
// 전부 그대로 살아 있고 계단만 얹힌다 - 머티리얼 ~140개를 이관하지 않는 근거가 이것이다.
//
// 주의: 이 패스는 화면을 읽는다. 피처의 Fetch Color Buffer를 켜야 하며
// 세로선(AnimeFilmScratch)과 반대다. 세로선보다 먼저 돌아야 한다 - 뒤에 두면 필름 긁힘까지
// 계단화돼 선이 밴드에 먹힌다(docs/AnimeFilmLook). 깊이를 읽어 피처 requirements = Depth.
Shader "Hidden/AnimeToonPosterize"
{
    Properties
    {
        _Steps      ("Steps", Range(2, 16))         = 8
        _Softness   ("Band Softness", Range(0, 0.5)) = 0.02
        _Strength   ("Strength", Range(0, 1))       = 1
        [ToggleUI] _LightOnly ("Light Only (needs SceneAlbedo feature)", Float) = 1
        _LightRange ("Light Range (above = untouched)", Range(0.5, 8)) = 2
        _LightBlur  ("Light Smoothing (px at 1080p, outer ring = 2x, 0 = off)", Range(0, 16)) = 6
        _LightBlurRange ("Light Smoothing Range (bands)", Range(0.1, 2)) = 1
        [Toggle(_POSTERIZE_RGB)] _PosterizeRGB ("Posterize RGB (off = luminance only)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Overlay"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        // Skip character faces (stencil bit 64, ScreenOutlineFaceMask) - blush gradients would turn into blotches.
        // Needs the feature's Bind Depth-Stencil; without a stencil the test always passes.
        Stencil
        {
            Ref 64
            ReadMask 64
            Comp NotEqual
        }

        Pass
        {
            Name "AnimeToonPosterize"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _POSTERIZE_RGB

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            // 피처 requirements에 Depth가 있어야 이 패스에 묶인다.
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Steps;
                float _Softness;
                float _Strength;
                float _PosterizeRGB;
                float _LightOnly;
                float _LightRange;
                float _LightBlur;
                float _LightBlurRange;
            CBUFFER_END

            // SceneAlbedoFeature가 채운다(불투명 물체의 텍스처 색, 알파 0 = 없음).
            TEXTURE2D_X(_SceneAlbedoTexture);
            float _SceneAlbedoReady;

            // 주의: 이 시점의 화면 값은 선형(linear)이다. sRGB 변환은 마지막 블릿이 한다.
            // 균등 간격으로 그냥 자르면 눈에 보이는 중간 밝기가 실제로는 0.01~0.05라
            // 전부 최하위 밴드로 눌려 화면이 통째로 검어진다. 그래서 지각 공간으로 옮겨
            // 자르고 되돌린다 - 밴드가 눈에 보이는 대로 고르게 퍼진다.
            // 단계 수만큼의 '레벨'로 반올림한다. floor가 아니라 round인 것이 중요하다 -
            // floor면 모든 픽셀이 반 밴드만큼 어두워져 화면 전체가 가라앉는다.
            // 분모가 steps가 아니라 steps - 1이라 최상단 레벨이 정확히 1.0에 닿는다.
            float Quantize(float x)
            {
                float levels = max(_Steps, 2.0) - 1.0;
                float scaled = LinearToSRGB(saturate(x)) * levels;
                float lower  = floor(scaled);
                float t      = scaled - lower;

                // _Softness = 0이면 완전한 계단. 키우면 경계만 아주 조금 무르게 한다 -
                // 하늘·안개처럼 넓은 그라데이션에서 계단이 압축 오류처럼 보이는 것을 막는다.
                float blend = _Softness <= 0.0
                    ? step(0.5, t)
                    : smoothstep(0.5 - _Softness, 0.5 + _Softness, t);

                return SRGBToLinear((lower + blend) / levels);
            }

            // 단계를 고를 빛 값을 주변 17탭(두 겹 고리)으로 다듬는다. 나눠도 텍스처가 조금 샌다 -
            // 반사광 · 환경광은 텍스처 색과 무관하게 더해지고, 톤매핑이 끝난 화면이라 나눗셈이
            // 정확하지 않다. 천장처럼 빛이 수백 픽셀에 걸쳐 완만하면 그 작은 잔떨림만으로
            // 경계가 크게 흔들려 톱니가 된다 - 그래서 넓게(바깥 고리 = 2 x _LightBlur) 섞는다.
            // 섞는 이웃: 같은 물체 면(알베도가 있고 깊이가 5% 안쪽)이고 빛 차가 _LightBlurRange
            // 밴드 안쪽인 탭. 빛 차 기준을 좁게 잡으면 경계 근처에서 이웃이 다 빠져 효과가 없다.
            float LightPerceptual(float light)
            {
                return LinearToSRGB(saturate(light / _LightRange));
            }

            float SmoothedLight(float2 uv, float light)
            {
                if (_LightBlur <= 0.0)
                    return light;

                float2 t = (_LightBlur * _ScreenParams.y / 1080.0) / _ScreenParams.xy;
                float range = max(_LightBlurRange, 0.05) / (max(_Steps, 2.0) - 1.0);
                float center = LightPerceptual(light);
                float centerDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float sum = center, weight = 1.0;

                [unroll] for (int i = 0; i < 16; i++)
                {
                    // 안쪽 고리 8탭은 0°부터, 바깥 고리 8탭은 22.5° 돌려 2배 거리
                    float ring = i < 8 ? 1.0 : 2.0;
                    float angle = (i % 8) * (PI / 4.0) + (i < 8 ? 0.0 : PI / 8.0);
                    float2 tapUV = uv + float2(cos(angle), sin(angle)) * t * ring;

                    float4 a = SAMPLE_TEXTURE2D_X(_SceneAlbedoTexture, sampler_PointClamp, tapUV);
                    float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, tapUV).rgb;
                    float d = LinearEyeDepth(SampleSceneDepth(tapUV), _ZBufferParams);
                    float p = LightPerceptual(Luminance(c) / max(Luminance(a.rgb), 0.02));

                    float w = step(0.5, a.a)
                            * step(abs(d - centerDepth), centerDepth * 0.05)
                            * saturate(1.0 - abs(p - center) / range);
                    sum += p * w;
                    weight += w;
                }
                return SRGBToLinear(sum / weight) * _LightRange;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                half3 posterized;

            #if defined(_POSTERIZE_RGB)
                // 채널마다 자른다. 색 수 자체가 줄어 인쇄물 느낌이 난다.
                posterized = half3(Quantize(source.r), Quantize(source.g), Quantize(source.b));
            #else
                // 밝기만 자른다. 색조·채도가 보존된 채 음영만 끊겨 셀 애니메이션에 가깝다.
                float lum = max(Luminance(source.rgb), 1e-3);
                // 톤매핑 전(HDR)이라 1을 넘는 값이 온다 - Quantize가 1로 눌러 어두워지지 않게 둔다.
                float ratio = lum >= 1.0 ? 1.0 : Quantize(lum) / lum;

                // 빛만 자른다(docs/AnimeFilmLook). 화면 색 = 텍스처 색 x 빛이라 화면 밝기를
                // 자르면 텍스처 얼룩이 단계 경계가 된다 - 경계가 빛 모양이 아니라 얼룩 모양이고,
                // 어두운 평면에서는 점으로 흩어진다. 텍스처 색으로 나눠 빛만 자르고 다시 곱하면
                // 경계는 빛을 따라 매끈해지고 텍스처 무늬는 단계 안에 남는다.
                // 빛이 _LightRange를 넘는 곳(네온 · 발광 · 강한 반사)은 그대로 둔다 -
                // 자르면 위 단계에 눌려 오히려 어두워진다. 경계에서 비율 1로 이어진다.
                float4 albedo = SAMPLE_TEXTURE2D_X(_SceneAlbedoTexture, sampler_PointClamp, input.texcoord);
                if (_LightOnly > 0.5 && _SceneAlbedoReady > 0.5 && albedo.a > 0.5)
                {
                    float light = lum / max(Luminance(albedo.rgb), 0.02);
                    ratio = light >= _LightRange ? 1.0 : Quantize(SmoothedLight(input.texcoord, light) / _LightRange) * _LightRange / light;
                }

                posterized = source.rgb * ratio;
            #endif

                half3 result = lerp(source.rgb, saturate(posterized), saturate(_Strength));
                return half4(result, source.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
