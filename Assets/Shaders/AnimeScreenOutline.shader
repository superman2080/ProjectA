// 화면 공간 외곽선 — 장면을 다 그린 뒤 픽셀마다 이웃의 깊이 · 노멀을 비교해 경계를 선으로 칠한다(docs/ScreenOutline).
// FullScreenPassRendererFeature(URP 내장, 이름 ScreenOutline)가 AfterRenderingPostProcessing에 ToonPosterize보다 먼저 찍는다.
//
// 이 셰이더도 화면을 읽지 않는다(Fetch Color Buffer 끔) — 선 픽셀만 하드웨어 블렌드로 얹는다.
// 깊이 · 노멀은 피처의 requirements(Depth | Normal)로 받는다. PC는 SSAO가 이미 DepthNormals를 만든다.
//
// 판정:
//   실루엣 선 = 대각 이웃의 선형 깊이 차이 / 가까운 쪽 깊이 > _DepthThreshold (거리에 비례해 커지는 차이를 상대값으로 본다)
//   안쪽 선   = 대각 이웃 노멀 사이 각 > _NormalAngle
//   하늘(깊이 최대)이 하나라도 끼면 선을 안 그린다 — 먼 건물 실루엣이 하늘에 붙어 지저분해진다(결정 1).
Shader "Hidden/AnimeScreenOutline"
{
    Properties
    {
        _LineColor      ("Line Color", Color)                    = (0.0627, 0.0745, 0.1098, 1)
        _LineWidth      ("Line Width (px at 1080p)", Range(0.5, 4)) = 1.5
        _DepthThreshold ("Depth Threshold (relative)", Range(0.001, 0.5)) = 0.06
        _NormalAngle    ("Normal Angle (deg)", Range(5, 90))     = 40
        _FadeStart      ("Fade Start (m)", Float)                = 25
        _FadeEnd        ("Fade End (m)", Float)                  = 80
        _Intensity      ("Intensity", Range(0, 1))               = 1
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
        Blend SrcAlpha OneMinusSrcAlpha

        // faces are marked with stencil bit 64 by Hidden/ScreenOutlineFaceMask — no lines drawn there
        // (needs the feature's Bind Depth-Stencil; the face silhouette is still drawn from the background side)
        Stencil
        {
            Ref 64
            ReadMask 64
            Comp NotEqual
        }

        Pass
        {
            Name "AnimeScreenOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LineColor;
                float _LineWidth;
                float _DepthThreshold;
                float _NormalAngle;
                float _FadeStart;
                float _FadeEnd;
                float _Intensity;
            CBUFFER_END

            bool IsSky(float rawDepth)
            {
            #if UNITY_REVERSED_Z
                return rawDepth <= 1e-6;
            #else
                return rawDepth >= 1.0 - 1e-6;
            #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                // 굵기는 1080p 기준 픽셀 — 해상도가 올라도 화면 대비 굵기가 같다.
                float px = _LineWidth * _ScreenParams.y / 1080.0;
                float2 t = px / _ScreenParams.xy * 0.5;

                float2 uv0 = uv + float2(-t.x,  t.y);
                float2 uv1 = uv + float2( t.x, -t.y);
                float2 uv2 = uv + float2( t.x,  t.y);
                float2 uv3 = uv + float2(-t.x, -t.y);

                float r0 = SampleSceneDepth(uv0);
                float r1 = SampleSceneDepth(uv1);
                float r2 = SampleSceneDepth(uv2);
                float r3 = SampleSceneDepth(uv3);
                if (IsSky(r0) || IsSky(r1) || IsSky(r2) || IsSky(r3)) return 0;

                float d0 = LinearEyeDepth(r0, _ZBufferParams);
                float d1 = LinearEyeDepth(r1, _ZBufferParams);
                float d2 = LinearEyeDepth(r2, _ZBufferParams);
                float d3 = LinearEyeDepth(r3, _ZBufferParams);

                // 실루엣: 대각 두 쌍(Roberts cross)의 상대 깊이 차이.
                float near = min(min(d0, d1), min(d2, d3));
                float rel = max(abs(d0 - d1), abs(d2 - d3)) / max(near, 1e-3);
                float depthEdge = rel > _DepthThreshold ? 1.0 : 0.0;

                // 안쪽 선: 대각 두 쌍의 노멀 사이 각.
                float3 n0 = SampleSceneNormals(uv0);
                float3 n1 = SampleSceneNormals(uv1);
                float3 n2 = SampleSceneNormals(uv2);
                float3 n3 = SampleSceneNormals(uv3);
                float cosMin = min(dot(n0, n1), dot(n2, n3));
                float normalEdge = cosMin < cos(radians(_NormalAngle)) ? 1.0 : 0.0;

                float edge = max(depthEdge, normalEdge);
                float fade = 1.0 - saturate((near - _FadeStart) / max(_FadeEnd - _FadeStart, 1e-3));
                return half4(_LineColor.rgb, edge * fade * _Intensity * _LineColor.a);
            }
            ENDHLSL
        }
    }
}
