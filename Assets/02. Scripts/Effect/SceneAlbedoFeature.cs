using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 불투명 물체의 텍스처 색(알베도)만 화면 크기 텍스처 `_SceneAlbedoTexture`로 그린다.
/// 툰 단색화(Hidden/AnimeToonPosterize)가 화면 색을 이것으로 나눠 빛만 단계로 자른다 —
/// 안 그러면 텍스처 얼룩이 단계 경계가 돼 경계가 빛 모양이 아니라 얼룩 모양이 된다.
/// 머티리얼은 그대로다(overrideShader가 원래 머티리얼 속성을 이름으로 받는다).
/// </summary>
public class SceneAlbedoFeature : ScriptableRendererFeature
{
    public Shader albedoShader;
    public LayerMask layerMask = ~0;

    SceneAlbedoPass pass;

    public override void Create()
    {
        pass = new SceneAlbedoPass { renderPassEvent = RenderPassEvent.AfterRenderingOpaques };
        Shader.SetGlobalFloat(SceneAlbedoPass.ReadyId, 0f);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        var type = renderingData.cameraData.cameraType;
        if (albedoShader == null || type == CameraType.Preview || type == CameraType.Reflection)
            return;
        pass.Setup(albedoShader, layerMask);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Dispose();
        Shader.SetGlobalFloat(SceneAlbedoPass.ReadyId, 0f);
    }

    class SceneAlbedoPass : ScriptableRenderPass
    {
        public static readonly int TextureId = Shader.PropertyToID("_SceneAlbedoTexture");
        public static readonly int ReadyId = Shader.PropertyToID("_SceneAlbedoReady");

        static readonly List<ShaderTagId> Tags = new()
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"),
        };

        Shader shader;
        LayerMask mask;
        // 가져온(import) 텍스처라 렌더 그래프가 메모리를 다른 패스와 나눠 쓰지 않는다 —
        // 읽는 쪽(풀스크린 패스)이 의존을 선언하지 않아 그래프 텍스처면 덮어써진다.
        RTHandle handle;

        class PassData
        {
            public RendererListHandle list;
        }

        public void Setup(Shader albedoShader, LayerMask layerMask)
        {
            shader = albedoShader;
            mask = layerMask;
        }

        public void Dispose()
        {
            handle?.Release();
            handle = null;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var camera = frameData.Get<UniversalCameraData>();
            var rendering = frameData.Get<UniversalRenderingData>();
            var lights = frameData.Get<UniversalLightData>();

            var desc = camera.cameraTargetDescriptor;
            desc.depthStencilFormat = GraphicsFormat.None;
            desc.depthBufferBits = 0;
            desc.msaaSamples = 1;
            desc.graphicsFormat = GraphicsFormat.R8G8B8A8_SRGB;
            RenderingUtils.ReAllocateHandleIfNeeded(ref handle, desc, FilterMode.Point, TextureWrapMode.Clamp, name: "_SceneAlbedoTexture");
            var target = renderGraph.ImportTexture(handle);

            var drawing = RenderingUtils.CreateDrawingSettings(Tags, rendering, camera, lights, SortingCriteria.CommonOpaque);
            drawing.overrideShader = shader;
            drawing.overrideShaderPassIndex = 0;
            var filtering = new FilteringSettings(RenderQueueRange.opaque, mask);

            using var builder = renderGraph.AddRasterRenderPass<PassData>("SceneAlbedo", out var data);
            data.list = renderGraph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filtering));
            builder.UseRendererList(data.list);
            builder.SetRenderAttachment(target, 0, AccessFlags.Write);
            builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetGlobalTextureAfterPass(target, TextureId);
            builder.SetRenderFunc((PassData d, RasterGraphContext context) =>
            {
                context.cmd.ClearRenderTarget(false, true, Color.clear);
                context.cmd.DrawRendererList(d.list);
                context.cmd.SetGlobalFloat(ReadyId, 1f);
            });
        }
    }
}
