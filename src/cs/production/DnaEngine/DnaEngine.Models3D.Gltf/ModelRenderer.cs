// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public sealed class ModelRenderer : Disposable
{
    private readonly GpuDevice _device;
    private readonly GpuGraphicsPipeline?[] _pipelines = new GpuGraphicsPipeline?[4];
    private readonly ModelLightList _lights = new();
    private Item[] _items = new Item[16];
    private int _itemCount;
    private GpuDataBuffer? _lightBuffer;
    private GpuTransferBuffer? _lightTransferBuffer;
    private int _lightBufferCapacity;
    private bool _isUploaded;

    private ModelRenderer(GpuDevice device)
    {
        _device = device;
    }

    public bool IsUsingLevelsOfDetail { get; set; } = true;

    public bool IsCulling { get; set; } = true;

    public int DrawnTriangleCount { get; private set; }

    public int DrawnPartCount { get; private set; }

    public SkyLight SkyLight { get; set; } = new();

    public static Result<ModelRenderer> Create(
        GpuDevice device,
        GpuTextureFormat colorFormat,
        GpuTextureFormat depthFormat)
    {
        var renderer = new ModelRenderer(device);
        var result = renderer.CreatePipelines(colorFormat, depthFormat);
        if (result.IsError)
        {
            renderer.Dispose();
            return result.Error;
        }

        return renderer;
    }

    public void Add(GpuModel model, Matrix4x4 world)
    {
        if (CheckNotDisposed("ModelRenderer.Add") && GpuModelStore.TryGet(model, "ModelRenderer.Add", out _))
        {
            AddItem(model, default, world);
        }
    }

    public void Add(GpuModelPose pose, Matrix4x4 world)
    {
        if (CheckNotDisposed("ModelRenderer.Add") && GpuModelStore.TryGetPose(pose, "ModelRenderer.Add", out var data, out _))
        {
            AddItem(data.Model, pose, world);
        }
    }

    public void Add(in DirectionalLight light, Matrix4x4 world)
    {
        if (CheckNotDisposed("ModelRenderer.Add"))
        {
            StartAdding();
            _lights.Add(light, world);
        }
    }

    public void Add(in PointLight light, Matrix4x4 world)
    {
        if (CheckNotDisposed("ModelRenderer.Add"))
        {
            StartAdding();
            _lights.Add(light, world);
        }
    }

    public void Add(in SpotLight light, Matrix4x4 world)
    {
        if (CheckNotDisposed("ModelRenderer.Add"))
        {
            StartAdding();
            _lights.Add(light, world);
        }
    }

    public void Add(World world)
    {
        if (!CheckNotDisposed("ModelRenderer.Add"))
        {
            return;
        }

        StartAdding();
        if (world.HasSingleton<SkyLight>())
        {
            SkyLight = world.GetSingleton<SkyLight>();
        }

        world.Run(new AddDirectionalLightsSystem { Lights = _lights });
        world.Run(new AddPointLightsSystem { Lights = _lights });
        world.Run(new AddSpotLightsSystem { Lights = _lights });
        world.Run(new AddModelsSystem { Renderer = this });
        world.Run(new AddPosedModelsSystem { Renderer = this });
    }

    public Result Upload(GpuCommandBuffer commandBuffer)
    {
        if (IsDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("ModelRenderer.Upload is for a model renderer that isn't disposed, and this one was disposed.");
            }

            return new Error(ErrorCode.Disposed, "The model renderer is disposed.");
        }

        _isUploaded = true;
        var result = UploadLights(commandBuffer);
        for (var i = 0; i < _itemCount; i++)
        {
            ref var item = ref _items[i];
            var itemResult = UploadPose(commandBuffer, ref item);
            if (itemResult.IsError)
            {
                item.Model = default;
                result = itemResult;
            }
        }

        return result;
    }

    public void Draw(
        GpuRenderPass renderPass,
        GpuTexture target,
        in Camera3D camera,
        Matrix4x4 cameraWorld)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("ModelRenderer.Draw is for a model renderer that isn't disposed, and this one was disposed.");
            return;
        }

        DrawnTriangleCount = 0;
        DrawnPartCount = 0;
        if (!_isUploaded || _lightBuffer == null)
        {
            return;
        }

        var skyLight = SkyLight;
        var skyColor = ModelLightList.GetColor(skyLight.SkyColor, skyLight.Intensity);
        var groundColor = ModelLightList.GetColor(skyLight.GroundColor, skyLight.Intensity);
        renderPass.CommandBuffer.PushFragmentShaderUniformData(new ModelLightingUniforms(skyColor, (uint)_lights.Count, groundColor), 1);

        var aspectRatio = (float)target.Width / Math.Max(target.Height, 1);
        var view = new View(camera.GetViewProjection(cameraWorld, aspectRatio), cameraWorld.Translation, camera.FieldOfView, target.Height);
        DrawItems(renderPass, view, _lightBuffer, isBlended: false);
        DrawItems(renderPass, view, _lightBuffer, isBlended: true);
    }

    internal void AddItem(
        GpuModel model,
        GpuModelPose pose,
        Matrix4x4 world)
    {
        StartAdding();
        if (_itemCount == _items.Length)
        {
            Array.Resize(ref _items, _items.Length * 2);
        }

        var normalTransform = Matrix4x4.Invert(world, out var inverse) ? Matrix4x4.Transpose(inverse) : world;
        _items[_itemCount++] = new Item(model, pose, world, normalTransform);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (!isDisposing)
        {
            return;
        }

        foreach (var pipeline in _pipelines)
        {
            pipeline?.Dispose();
        }

        DisposeLightBuffers();
    }

    private static Result UploadPose(GpuCommandBuffer commandBuffer, ref Item item)
    {
        if (!GpuModelStore.TryGet(item.Model, "ModelRenderer.Upload", out var model))
        {
            return new Error(ErrorCode.Disposed, "A model was unloaded before it was drawn.");
        }

        if (item.Pose.IsValid)
        {
            return GpuModelStore.TryGetPose(item.Pose, "ModelRenderer.Upload", out var pose, out _)
                ? pose.Upload(commandBuffer, model)
                : new Error(ErrorCode.Disposed, "A pose was destroyed before it was drawn.");
        }

        var restPose = GpuModelStore.GetRestPose(model);
        item.Pose = model.RestPose;
        if (restPose == null)
        {
            return new Error(ErrorCode.Disposed, "A model was unloaded before it was drawn.");
        }

        return restPose.IsUploaded(model) ? Result.Success : restPose.Upload(commandBuffer, model);
    }

    private static int GetPipelineIndex(bool isBlended, bool isDoubleSided)
    {
        return (isBlended ? 2 : 0) + (isDoubleSided ? 1 : 0);
    }

    private static void DrawPart(
        GpuRenderPass renderPass,
        in GpuModelPart part,
        Vector3 cameraPosition)
    {
        var material = part.Material;
        var baseColor = material.BaseColor;
        renderPass.CommandBuffer.PushFragmentShaderUniformData(new ModelFragmentUniforms(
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
    }

    private void DrawItems(
        GpuRenderPass renderPass,
        in View view,
        GpuDataBuffer lights,
        bool isBlended)
    {
        GpuGraphicsPipeline? boundPipeline = null;
        GpuModelData? boundModel = null;
        GpuModelPoseData? boundPose = null;
        for (var i = 0; i < _itemCount; i++)
        {
            ref readonly var item = ref _items[i];
            if (!GpuModelStore.TryGet(item.Model, out var model) || !GpuModelStore.TryGetPose(item.Pose, out var pose) ||
                !pose.TryGetJointBuffer(model, "ModelRenderer.Draw", out var joints) ||
                !pose.TryGetMorphBuffer(model, "ModelRenderer.Draw", out var morphOffsets))
            {
                continue;
            }

            var worldViewProjection = item.World * view.ViewProjection;
            var frustum = new Frustum(worldViewProjection);
            var partBounds = pose.PartBounds;
            var parts = model.Parts;
            for (var partIndex = 0; partIndex < parts.Length; partIndex++)
            {
                ref readonly var part = ref parts[partIndex];
                if (part.Material.AlphaMode == GpuModelAlphaMode.Blend != isBlended)
                {
                    continue;
                }

                if (IsCulling && partIndex < partBounds.Length && !frustum.CanSee(partBounds[partIndex].Min, partBounds[partIndex].Max))
                {
                    continue;
                }

                var pipeline = _pipelines[GetPipelineIndex(isBlended, part.Material.IsDoubleSided)]!;
                if (pipeline != boundPipeline)
                {
                    renderPass.BindPipeline(pipeline);
                    renderPass.BindFragmentStorageBuffer(lights);
                    boundPipeline = pipeline;
                    boundModel = null;
                    boundPose = null;
                }

                if (model != boundModel)
                {
                    renderPass.BindVertexBuffer(model.VertexBuffer);
                    renderPass.BindIndexBuffer(model.IndexBuffer, 0, sizeof(uint));
                    boundModel = model;
                }

                if (pose != boundPose)
                {
                    renderPass.BindVertexStorageBuffer(joints, 0);
                    renderPass.BindVertexStorageBuffer(morphOffsets, 1);
                    boundPose = pose;
                }

                renderPass.CommandBuffer.PushVertexShaderUniformData(
                    new ModelVertexUniforms(worldViewProjection, item.World, item.NormalTransform, (uint)part.FirstJoint, (uint)part.FirstMorphVertex));
                DrawPart(renderPass, part, view.CameraPosition);
                var levelOfDetail = IsUsingLevelsOfDetail
                    ? part.GetLevelOfDetail(item.World, view.CameraPosition, view.FieldOfView, view.ScreenHeight)
                    : part.GetLevelOfDetail(0);
                renderPass.DrawModelPart(levelOfDetail);
                DrawnTriangleCount += levelOfDetail.IndexCount / 3;
                DrawnPartCount++;
            }
        }
    }

    private void StartAdding()
    {
        if (!_isUploaded)
        {
            return;
        }

        _itemCount = 0;
        _lights.Clear();
        _isUploaded = false;
    }

    private Result UploadLights(GpuCommandBuffer commandBuffer)
    {
        if (_lightBuffer == null || _lightTransferBuffer == null || _lightBufferCapacity != _lights.Capacity)
        {
            DisposeLightBuffers();
            var bufferResult = _device.CreateDataBuffer<ModelLight>(_lights.Capacity, "Model lights", GpuDataBufferUsages.GraphicsStorageRead);
            if (!bufferResult.TryGetValue(out _lightBuffer))
            {
                return bufferResult.Error;
            }

            var transferBufferResult = _device.CreateUploadTransferBuffer(checked(_lights.Capacity * Unsafe.SizeOf<ModelLight>()));
            if (!transferBufferResult.TryGetValue(out _lightTransferBuffer))
            {
                return transferBufferResult.Error;
            }

            _lightBufferCapacity = _lights.Capacity;
        }

        var lights = MemoryMarshal.AsBytes(_lights.AsSpan());
        if (lights.IsEmpty)
        {
            return Result.Success;
        }

        var destination = _lightTransferBuffer.MapAsSpan(true);
        if (destination.IsEmpty)
        {
            return new Error(ErrorCode.NativeFunctionFailed, "The lights' transfer buffer can't be mapped.");
        }

        lights.CopyTo(destination);
        _lightTransferBuffer.Unmap();
        using (var copyPass = commandBuffer.BeginCopyPass())
        {
            copyPass.UploadToDataBuffer(_lightTransferBuffer, 0, _lightBuffer, 0, lights.Length, true);
            copyPass.End();
        }

        return Result.Success;
    }

    private void DisposeLightBuffers()
    {
        _lightBuffer?.Dispose();
        _lightTransferBuffer?.Dispose();
        _lightBuffer = null;
        _lightTransferBuffer = null;
    }

    private bool CheckNotDisposed(string function)
    {
        if (!IsDisposed)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"{function} is for a model renderer that isn't disposed, and this one was disposed.");
        }

        return false;
    }

    private Result CreatePipelines(GpuTextureFormat colorFormat, GpuTextureFormat depthFormat)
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
                for (var i = 0; i < _pipelines.Length; i++)
                {
                    var isBlended = i >= 2;
                    var isDoubleSided = i % 2 == 1;
                    var pipelineResult = CreatePipeline(vertexShader, fragmentShader, colorFormat, depthFormat, isBlended, isDoubleSided);
                    if (!pipelineResult.TryGetValue(out _pipelines[GetPipelineIndex(isBlended, isDoubleSided)]))
                    {
                        return pipelineResult.Error;
                    }
                }
            }
        }

        return Result.Success;
    }

    private Result<GpuGraphicsPipeline> CreatePipeline(
        GpuGraphicsShader vertexShader,
        GpuGraphicsShader fragmentShader,
        GpuTextureFormat colorFormat,
        GpuTextureFormat depthFormat,
        bool isBlended,
        bool isDoubleSided)
    {
        using var options = new GpuGraphicsPipelineOptions
        {
            VertexShader = vertexShader,
            FragmentShader = fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList,
            IsEnabledDepthStencilRenderTarget = true,
            DepthStencilRenderTargetFormat = depthFormat
        };
        options.SetRenderTargetColor(colorFormat);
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
            blendState.ColorBlendOp = SDL.Interop.SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
            blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
            blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
            blendState.AlphaBlendOp = SDL.Interop.SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        }

        return _device.CreateGraphicsPipeline(options);
    }

    private Result<GpuGraphicsShader> LoadShader(GpuGraphicsShaderStage stage)
    {
        using var stream = typeof(ModelRenderer).Assembly.GetManifestResourceStream("Model.shader")!;
        var cookedShader = new byte[stream.Length];
        stream.ReadExactly(cookedShader);
        return _device.CreateGraphicsShader("Model", cookedShader, stage);
    }

    private record struct Item(
        GpuModel Model,
        GpuModelPose Pose,
        Matrix4x4 World,
        Matrix4x4 NormalTransform);

    private readonly record struct View(
        Matrix4x4 ViewProjection,
        Vector3 CameraPosition,
        float FieldOfView,
        int ScreenHeight);
}
