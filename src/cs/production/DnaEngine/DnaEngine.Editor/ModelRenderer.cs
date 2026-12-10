// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Models3D.Gltf;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed unsafe class ModelRenderer : IDisposable
{
    private const GpuTextureFormat ColorFormat = GpuTextureFormat.R8G8B8A8_UNORM;

    private readonly GpuDevice _device;
    private readonly Dictionary<(bool IsBlended, bool IsDoubleSided), GpuGraphicsPipeline> _pipelines = [];
    private GpuTexture? _texture;
    private GpuTexture? _depthTexture;

    private ModelRenderer(GpuDevice device)
    {
        _device = device;
    }

    public GpuTexture? Texture => _texture;

    public static Result<ModelRenderer> Create(GpuDevice device)
    {
        var renderer = new ModelRenderer(device);
        var result = renderer.CreatePipelines();
        if (result.IsError)
        {
            renderer.Dispose();
            return result.Error;
        }

        return renderer;
    }

    public Result Resize(int width, int height)
    {
        if (Texture != null && _depthTexture != null && Texture.Width == width && Texture.Height == height)
        {
            return Result.Success;
        }

        _texture?.Dispose();
        _depthTexture?.Dispose();
        _texture = null;
        _depthTexture = null;
        var textureResult = CreateTexture(ColorFormat, GpuTextureUsages.ColorRenderTarget | GpuTextureUsages.Sampler, width, height);
        if (!textureResult.TryGetValue(out _texture))
        {
            return textureResult.Error;
        }

        var depthTextureResult = CreateTexture(_device.SupportedDepthStencilTargetFormat, GpuTextureUsages.DepthStencilRenderTarget, width, height);
        return depthTextureResult.TryGetValue(out _depthTexture) ? Result.Success : depthTextureResult.Error;
    }

    public void Draw(
        GpuCommandBuffer commandBuffer,
        GpuModel model,
        GpuModelPose pose,
        OrbitCamera camera)
    {
        if (Texture == null || _depthTexture == null || pose.Upload(commandBuffer).IsError)
        {
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(
            new GpuRenderTargetInfoDepthStencil
            {
                Texture = _depthTexture,
                ClearDepth = 1,
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.DontCare,
                StencilLoadOperation = GpuRenderTargetLoadOperation.DontCare,
                StencilStoreOp = GpuRenderTargetStoreOp.DontCare,
                IsTextureCycled = true
            },
            new GpuRenderTargetInfoColor
            {
                Texture = Texture,
                ClearColor = new Rgba32F(0.2f, 0.21f, 0.23f, 1),
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store,
                IsTextureCycled = true
            });

        var aspectRatio = (float)Texture.Width / Texture.Height;
        var viewProjection = camera.GetViewProjection(model.BoundsMin, model.BoundsMax, aspectRatio);
        var cameraPosition = camera.GetPosition(model.BoundsMin, model.BoundsMax, aspectRatio);
        GpuGraphicsPipeline? boundPipeline = null;
        for (var pass = 0; pass < 2; pass++)
        {
            var isBlended = pass == 1;
            foreach (ref readonly var part in model.Parts)
            {
                if (part.Material.AlphaMode == GpuModelAlphaMode.Blend != isBlended)
                {
                    continue;
                }

                var pipeline = _pipelines[(isBlended, part.Material.IsDoubleSided)];
                if (pipeline != boundPipeline)
                {
                    renderPass.BindPipeline(pipeline);
                    renderPass.BindModel(model);
                    renderPass.BindModelPose(pose);
                    renderPass.BindModelMorphTargets(pose);
                    boundPipeline = pipeline;
                }

                commandBuffer.PushVertexShaderUniformData(
                    new ModelVertexUniforms(viewProjection, Matrix4x4.Identity, (uint)part.FirstJoint, (uint)part.FirstMorphVertex));
                DrawPart(commandBuffer, renderPass, part, cameraPosition);
            }
        }

        renderPass.End();
    }

    public void Dispose()
    {
        _depthTexture?.Dispose();
        _texture?.Dispose();
        foreach (var pipeline in _pipelines.Values)
        {
            pipeline.Dispose();
        }

        _pipelines.Clear();
    }

    private static void DrawPart(
        GpuCommandBuffer commandBuffer,
        GpuRenderPass renderPass,
        in GpuModelPart part,
        Vector3 cameraPosition)
    {
        var material = part.Material;
        var baseColor = material.BaseColor;
        commandBuffer.PushFragmentShaderUniformData(new ModelFragmentUniforms(
            new Vector4(baseColor.R, baseColor.G, baseColor.B, baseColor.A),
            new Vector4(material.Emissive, 0),
            cameraPosition,
            material.AlphaMode == GpuModelAlphaMode.Mask ? material.AlphaCutoff : 0,
            material.NormalScale,
            material.Metallic,
            material.Roughness,
            material.OcclusionStrength,
            material.AlphaMode == GpuModelAlphaMode.Blend ? 0 : 1));
        renderPass.BindModelTexture(material.BaseColorTexture, 0);
        renderPass.BindModelTexture(material.EmissiveTexture, 1);
        renderPass.BindModelTexture(material.NormalTexture, 2);
        renderPass.BindModelTexture(material.MetallicRoughnessTexture, 3);
        renderPass.BindModelTexture(material.OcclusionTexture, 4);
        renderPass.DrawModelPart(part);
    }

    private Result<GpuTexture> CreateTexture(
        GpuTextureFormat format,
        GpuTextureUsages usages,
        int width,
        int height)
    {
        using var options = new GpuTextureOptions
        {
            Name = "Editor model",
            Type = GpuTextureType.TwoDimensional,
            Format = format,
            Usage = usages,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return _device.CreateTexture(options);
    }

    private Result CreatePipelines()
    {
        var vertexShaderResult = LoadShader(GpuGraphicsShaderStage.Vertex);
        if (!vertexShaderResult.TryGetValue(out var vertexShader))
        {
            return vertexShaderResult.Error;
        }

        using (vertexShader)
        {
            var fragmentShaderResult = LoadShader(GpuGraphicsShaderStage.Fragment);
            if (!fragmentShaderResult.TryGetValue(out var fragmentShader))
            {
                return fragmentShaderResult.Error;
            }

            using (fragmentShader)
            {
                foreach (var isBlended in (bool[])[false, true])
                {
                    foreach (var isDoubleSided in (bool[])[false, true])
                    {
                        var result = CreatePipeline(vertexShader, fragmentShader, isBlended, isDoubleSided);
                        if (result.IsError)
                        {
                            return result;
                        }
                    }
                }
            }
        }

        return Result.Success;
    }

    private Result CreatePipeline(
        GpuGraphicsShader vertexShader,
        GpuGraphicsShader fragmentShader,
        bool isBlended,
        bool isDoubleSided)
    {
        using var options = new GpuGraphicsPipelineOptions
        {
            VertexShader = vertexShader,
            FragmentShader = fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList,
            IsEnabledDepthStencilRenderTarget = true,
            DepthStencilRenderTargetFormat = _device.SupportedDepthStencilTargetFormat
        };
        options.SetRenderTargetColor(ColorFormat);
        options.SetVertexAttributes<GpuModelVertex>();
        options.SetVertexBufferDescription<GpuModelVertex>();
        options.RasterizerState.CullMode = isDoubleSided ? GpuGraphicsPipelineCullMode.None : GpuGraphicsPipelineCullMode.Back;
        options.RasterizerState.FrontFace = GpuGraphicsPipelineFrontFace.CounterClockwise;
        options.DepthStencilState.IsEnabledDepthTest = true;
        options.DepthStencilState.IsEnabledDepthWrite = !isBlended;
        options.DepthStencilState.CompareOp = GpuCompareOp.Less;
        if (isBlended)
        {
            var blendState = options.ColorRenderTargets[0].BlendState;
            blendState.IsEnabledBlend = true;
            blendState.SourceColorBlendFactor = GpuBlendFactor.SourceAlpha;
            blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
            blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
            blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
            blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
            blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        }

        var pipelineResult = _device.CreateGraphicsPipeline(options);
        if (!pipelineResult.TryGetValue(out var pipeline))
        {
            return pipelineResult.Error;
        }

        _pipelines.Add((isBlended, isDoubleSided), pipeline);
        return Result.Success;
    }

    private Result<GpuGraphicsShader> LoadShader(GpuGraphicsShaderStage stage)
    {
        using var stream = typeof(ModelRenderer).Assembly.GetManifestResourceStream("Model.shader")!;
        var cookedShader = new byte[stream.Length];
        stream.ReadExactly(cookedShader);
        return _device.CreateGraphicsShader("Model", cookedShader, stage);
    }
}
