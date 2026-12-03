// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.SDL;
using bottlenoselabs.SDL.Models3D.Gltf;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.GameEngine.Editor;

// Draws a model into a texture, for the editor to show. With its own shaders, because the game's can need anything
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

    // What was drawn last, once there's a size
    public GpuTexture? Texture => _texture;

    public static bool TryCreate(GpuDevice device, [NotNullWhen(true)] out ModelRenderer? renderer)
    {
        renderer = new ModelRenderer(device);
        if (renderer.TryCreatePipelines())
        {
            return true;
        }

        renderer.Dispose();
        renderer = null;
        return false;
    }

    public bool TryResize(int width, int height)
    {
        if (Texture != null && _depthTexture != null && Texture.Width == width && Texture.Height == height)
        {
            return true;
        }

        _texture?.Dispose();
        _depthTexture?.Dispose();
        _texture = null;
        _depthTexture = null;
        return TryCreateTexture(ColorFormat, GpuTextureUsages.ColorRenderTarget | GpuTextureUsages.Sampler, width, height, out _texture) &&
               TryCreateTexture(
                   _device.SupportedDepthStencilTargetFormat, GpuTextureUsages.DepthStencilRenderTarget, width, height, out _depthTexture);
    }

    public void Draw(GpuCommandBuffer commandBuffer, GpuModel model, GpuModelPose pose, OrbitCamera camera)
    {
        if (Texture == null || _depthTexture == null || !pose.TryUpload(commandBuffer))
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
        // What's see-through comes last, over everything else
        for (var pass = 0; pass < 2; pass++)
        {
            var isBlended = pass == 1;
            foreach (var part in model.Parts)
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
                    new ModelVertexUniforms(viewProjection, Matrix4x4.Identity, part.FirstJoint, part.FirstMorphVertex));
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

    private static void DrawPart(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass, GpuModelPart part, Vector3 cameraPosition)
    {
        var material = part.Material;
        commandBuffer.PushFragmentShaderUniformData(new ModelFragmentUniforms(
            material.BaseColor,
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

    private bool TryCreateTexture(
        GpuTextureFormat format,
        GpuTextureUsages usages,
        int width,
        int height,
        [NotNullWhen(true)] out GpuTexture? texture)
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
        return _device.TryCreateTexture(options, out texture);
    }

    private bool TryCreatePipelines()
    {
        using var vertexShader = LoadShader("Model.vert", GpuGraphicsShaderStage.Vertex);
        using var fragmentShader = LoadShader("Model.frag", GpuGraphicsShaderStage.Fragment);
        if (vertexShader == null || fragmentShader == null)
        {
            return false;
        }

        foreach (var isBlended in (bool[])[false, true])
        {
            foreach (var isDoubleSided in (bool[])[false, true])
            {
                if (!TryCreatePipeline(vertexShader, fragmentShader, isBlended, isDoubleSided))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool TryCreatePipeline(GpuGraphicsShader vertexShader, GpuGraphicsShader fragmentShader, bool isBlended, bool isDoubleSided)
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

        if (!_device.TryCreateGraphicsPipeline(options, out var pipeline))
        {
            return false;
        }

        _pipelines.Add((isBlended, isDoubleSided), pipeline);
        return true;
    }

    private GpuGraphicsShader? LoadShader(string name, GpuGraphicsShaderStage stage)
    {
        var (format, extension, entryPoint) = _device.SupportedShaderFormats switch
        {
            var formats when (formats & GpuShaderFormats.SPIRV) != 0 => (GpuShaderFormats.SPIRV, ".spv", "main"),
            var formats when (formats & GpuShaderFormats.MSL) != 0 => (GpuShaderFormats.MSL, ".msl", "main0"),
            _ => (GpuShaderFormats.DXIL, ".dxil", "main")
        };

        using var stream = typeof(ModelRenderer).Assembly.GetManifestResourceStream(name + extension)!;
        var code = new byte[stream.Length];
        stream.ReadExactly(code);
        fixed (byte* codePointer = code)
        {
            using var options = new GpuGraphicsShaderOptions
            {
                DataPointer = (IntPtr)codePointer,
                DataSize = code.Length,
                Format = format,
                EntryPoint = entryPoint,
                Stage = stage,
                SamplerCount = stage == GpuGraphicsShaderStage.Fragment ? 5 : 0,
                StorageBufferCount = stage == GpuGraphicsShaderStage.Vertex ? 2 : 0,
                UniformBufferCount = 1
            };
            return _device.TryCreateGraphicsShader(options, out var shader) ? shader : null;
        }
    }
}
