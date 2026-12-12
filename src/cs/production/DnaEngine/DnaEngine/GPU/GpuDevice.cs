// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe partial class GpuDevice : NativeHandleTyped<SDL_GPUDevice>
{
    internal readonly Pool<GpuRenderPass> PoolRenderPass;
    internal readonly Pool<GpuComputePass> PoolComputePass;
    internal readonly ArenaNativeAllocator Allocator;

    private readonly ILogger<GpuDevice> _logger;
    private readonly Pool<GpuCommandBuffer> _poolCommandBuffer;

    public GpuDriver Driver { get; }

    public GpuShaderFormats SupportedShaderFormats { get; }

    public GpuTextureFormat SupportedDepthStencilTargetFormat { get; }

    public int AllowedFramesInFlight { get; private set; } = 2;

    private GpuDevice(
        ILogger<GpuDevice> logger,
        SDL_GPUDevice* handle,
        GpuDriver driver,
        ArenaNativeAllocator allocator,
        GpuDeviceOptions options,
        bool isEnabledPoolLeakTracking)
    {
        _logger = logger;
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        Driver = driver;
        Allocator = allocator;
        _isLowPowerMode = options.IsLowPowerMode;
        _poolCommandBuffer = new Pool<GpuCommandBuffer>(
            _logger, () => new GpuCommandBuffer(this), "GpuCommandBuffers", isEnabledTrackLeaks: isEnabledPoolLeakTracking);
        PoolRenderPass = new Pool<GpuRenderPass>(
            _logger, () => new GpuRenderPass(this), "GpuRenderPasses", isEnabledTrackLeaks: isEnabledPoolLeakTracking);
        PoolComputePass = new Pool<GpuComputePass>(
            _logger, () => new GpuComputePass(this), "GpuComputePass", isEnabledTrackLeaks: isEnabledPoolLeakTracking);

        SupportedShaderFormats = (GpuShaderFormats)(uint)SDL_GetGPUShaderFormats(HandleTyped);
        Uploads = new GpuUploads(this, logger, options.UploadBytesPerFrame);

        if (SDL_GPUTextureSupportsFormat(
                HandleTyped,
                SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D24_UNORM_S8_UINT,
                SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
                SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET))
        {
            SupportedDepthStencilTargetFormat = (GpuTextureFormat)SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D24_UNORM_S8_UINT;
        }
        else if (SDL_GPUTextureSupportsFormat(
                     HandleTyped,
                     SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D32_FLOAT_S8_UINT,
                     SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
                     SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET))
        {
            SupportedDepthStencilTargetFormat = (GpuTextureFormat)SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D32_FLOAT_S8_UINT;
        }
        else
        {
            SupportedDepthStencilTargetFormat = GpuTextureFormat.Invalid;
        }
    }

    internal static Result<GpuDevice> Create(
        ILogger<GpuDevice> logger,
        GpuDeviceOptions? options,
        bool isEnabledPoolLeakTracking)
    {
        using var defaultOptions = new GpuDeviceOptions
        {
            ShaderFormats = GpuShaderFormats.None,
            Driver = null,
            IsDebugMode = true,
            IsLowPowerMode = false
        };
        options ??= defaultOptions;

        var driverName = options.Driver switch
        {
            GpuDriver.Vulkan => "vulkan",
            GpuDriver.DirectX12 => "direct3d12",
            GpuDriver.Metal => "metal",
            _ => string.Empty
        };

        var shaderFormats = options.ShaderFormats;
        if (shaderFormats == GpuShaderFormats.None)
        {
            var platform = Application.Current.Platform;
            switch (platform)
            {
                case Platform.Windows:
                    shaderFormats |= GpuShaderFormats.DXIL;
                    break;
                case Platform.macOS:
                case Platform.iOS:
                    shaderFormats |= GpuShaderFormats.MSL | GpuShaderFormats.MetalLib;
                    break;
                case Platform.Linux:
                case Platform.Android:
                    shaderFormats |= GpuShaderFormats.SPIRV;
                    break;
                case Platform.Unknown:
                default:
                    return new Error(ErrorCode.NotSupported, $"DNA Engine has no shader formats for the platform {platform}: set GpuDeviceOptions.ShaderFormats.");
            }
        }

        var allocator = new ArenaNativeAllocator(1024);
        var properties = SDL_CreateProperties();
        SDL_SetBooleanProperty(
            properties, SDL_PROP_GPU_DEVICE_CREATE_DEBUGMODE_BOOLEAN, options.IsDebugMode);
        SDL_SetBooleanProperty(
            properties, SDL_PROP_GPU_DEVICE_CREATE_PREFERLOWPOWER_BOOLEAN, options.IsLowPowerMode);

        if (!string.IsNullOrEmpty(driverName))
        {
            var driverNameC = allocator.AllocateCString(driverName);
            SDL_SetStringProperty(properties, SDL_PROP_GPU_DEVICE_CREATE_NAME_STRING, driverNameC);
        }

        if ((shaderFormats & GpuShaderFormats.Private) != 0)
        {
            SDL_SetBooleanProperty(properties, SDL_PROP_GPU_DEVICE_CREATE_SHADERS_PRIVATE_BOOLEAN, true);
        }

        if ((shaderFormats & GpuShaderFormats.SPIRV) != 0)
        {
            SDL_SetBooleanProperty(properties, SDL_PROP_GPU_DEVICE_CREATE_SHADERS_SPIRV_BOOLEAN, true);
        }

        if ((shaderFormats & GpuShaderFormats.DXBC) != 0)
        {
            SDL_SetBooleanProperty(properties, SDL_PROP_GPU_DEVICE_CREATE_SHADERS_DXBC_BOOLEAN, true);
        }

        if ((shaderFormats & GpuShaderFormats.DXIL) != 0)
        {
            SDL_SetBooleanProperty(properties, SDL_PROP_GPU_DEVICE_CREATE_SHADERS_DXIL_BOOLEAN, true);
        }

        if ((shaderFormats & GpuShaderFormats.MSL) != 0)
        {
            SDL_SetBooleanProperty(properties, SDL_PROP_GPU_DEVICE_CREATE_SHADERS_MSL_BOOLEAN, true);
        }

        if ((shaderFormats & GpuShaderFormats.MetalLib) != 0)
        {
            SDL_SetBooleanProperty(properties, SDL_PROP_GPU_DEVICE_CREATE_SHADERS_METALLIB_BOOLEAN, true);
        }

        var handle = SDL_CreateGPUDeviceWithProperties(properties);
        SDL_DestroyProperties(properties);
        allocator.Reset();
        if (handle == null)
        {
            allocator.Dispose();
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUDeviceWithProperties));
        }

        var driver = GetDriver(handle);
        if (driver.IsError)
        {
            SDL_DestroyGPUDevice(handle);
            allocator.Dispose();
            return driver.Error;
        }

        GpuMemoryInfo.Current.OnGpuDeviceMade();
        return new GpuDevice(logger, handle, driver.Value, allocator, options, isEnabledPoolLeakTracking);
    }

    public Result ClaimWindow(Window window)
    {
        if (window.IsClaimed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("GpuDevice.ClaimWindow claims a window that isn't claimed, and this one is.");
            }

            return new Error(ErrorCode.NotSupported, "The window is claimed already.");
        }

        if (!SDL_ClaimWindowForGPUDevice(HandleTyped, (SDL_Window*)window.Handle))
        {
            return Error.NativeFunctionFailed(nameof(SDL_ClaimWindowForGPUDevice));
        }

        window.Swapchain = new GpuSwapchain(this, window);
        return Result.Success;
    }

    public void ReleaseWindow(Window window)
    {
        if (!window.IsClaimed)
        {
            return;
        }

        window.Swapchain!.Dispose();
        window.Swapchain = null;
    }

    public Result SetAllowedFramesInFlight(int count)
    {
        if (count is < 1 or > 3)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"GpuDevice.SetAllowedFramesInFlight allows from 1 to 3 frames in flight, not {count}.");
            }

            return new Error(ErrorCode.OutOfRange, $"A GPU allows from 1 to 3 frames in flight, not {count}.");
        }

        if (!SDL_SetGPUAllowedFramesInFlight(HandleTyped, (uint)count))
        {
            return Error.NativeFunctionFailed(nameof(SDL_SetGPUAllowedFramesInFlight));
        }

        AllowedFramesInFlight = count;
        return Result.Success;
    }

    public Result<GpuCommandBuffer> GetCommandBuffer()
    {
        var handle = SDL_AcquireGPUCommandBuffer(HandleTyped);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_AcquireGPUCommandBuffer));
        }

        var commandBuffer = _poolCommandBuffer.GetOrCreate()!;
        commandBuffer.Set(handle);
        return commandBuffer;
    }

    public Result<GpuGraphicsShader> CreateGraphicsShader(GpuGraphicsShaderOptions options)
    {
        SDL_GPUShaderCreateInfo info = default;
        info.code = (byte*)options.DataPointer;
        info.code_size = (ulong)options.DataSize;
        info.entrypoint = options.Allocator.AllocateCString(options.EntryPoint);
        var shaderFormat = (SDL_GPUShaderFormat)(uint)options.Format;
        info.format = shaderFormat;
        info.stage = (SDL_GPUShaderStage)options.Stage;
        info.num_samplers = (uint)Math.Max(options.SamplerCount, 0);
        info.num_uniform_buffers = (uint)Math.Max(options.UniformBufferCount, 0);
        info.num_storage_buffers = (uint)Math.Max(options.StorageBufferCount, 0);
        info.num_storage_textures = (uint)Math.Max(options.StorageTextureCount, 0);

        var handle = SDL_CreateGPUShader(HandleTyped, &info);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUShader));
        }

        return new GpuGraphicsShader(this, handle, options.Format, options.Stage);
    }

    public Result<GpuComputeShader> CreateComputeShader(GpuComputeShaderOptions options)
    {
        var createInfo = default(SDL_GPUComputePipelineCreateInfo);
        createInfo.code = (byte*)options.DataPointer;
        createInfo.code_size = (ulong)options.DataSize;
        createInfo.entrypoint = options.Allocator.AllocateCString(options.EntryPoint);
        createInfo.format = (uint)options.Format;
        createInfo.num_samplers = (uint)options.SamplerCount;
        createInfo.num_readonly_storage_textures = (uint)options.ReadOnlyStorageTexturesCount;
        createInfo.num_readonly_storage_buffers = (uint)options.ReadOnlyStorageBuffersCount;
        createInfo.num_readwrite_storage_textures = (uint)options.ReadWriteStorageTexturesCount;
        createInfo.num_readwrite_storage_buffers = (uint)options.ReadWriteStorageBuffersCount;
        createInfo.num_uniform_buffers = (uint)options.UniformBuffersCount;
        createInfo.threadcount_x = (uint)options.ThreadsXCount;
        createInfo.threadcount_y = (uint)options.ThreadsYCount;
        createInfo.threadcount_z = (uint)options.ThreadsZCount;

        var handle = SDL_CreateGPUComputePipeline(HandleTyped, &createInfo);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUComputePipeline));
        }

        return new GpuComputeShader(this, handle);
    }

    public Result<GpuGraphicsPipeline> CreateGraphicsPipeline(GpuGraphicsPipelineOptions options)
    {
        if (options.VertexShader == null || options.FragmentShader == null)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("GpuDevice.CreateGraphicsPipeline takes options with a vertex shader and a fragment shader.");
            }

            return new Error(ErrorCode.NotSupported, "A graphics pipeline has a vertex shader and a fragment shader.");
        }

        var info = default(SDL_GPUGraphicsPipelineCreateInfo);
        info.vertex_shader = (SDL_GPUShader*)options.VertexShader.Handle;
        info.fragment_shader = (SDL_GPUShader*)options.FragmentShader.Handle;

        ref var vertexInputState = ref info.vertex_input_state;
        vertexInputState.vertex_buffer_descriptions =
            (SDL_GPUVertexBufferDescription*)options.VertexInputState.VertexBufferDescriptionsArrayPointer;
        vertexInputState.num_vertex_buffers = (uint)options.VertexInputState.VertexBufferDescriptionCount;
        vertexInputState.vertex_attributes = (SDL_GPUVertexAttribute*)options.VertexInputState.VertexAttributesArrayPointer;
        vertexInputState.num_vertex_attributes = (uint)options.VertexInputState.VertexAttributeCount;

        info.primitive_type = (SDL_GPUPrimitiveType)options.PrimitiveType;

        ref var rasterizerState = ref info.rasterizer_state;
        {
            rasterizerState.fill_mode = (SDL_GPUFillMode)options.RasterizerState.FillMode;
            rasterizerState.cull_mode = (SDL_GPUCullMode)options.RasterizerState.CullMode;
            rasterizerState.front_face = (SDL_GPUFrontFace)options.RasterizerState.FrontFace;
            rasterizerState.depth_bias_constant_factor = options.RasterizerState.DepthBiasConstantFactor;
            rasterizerState.depth_bias_clamp = options.RasterizerState.DepthBiasClamp;
            rasterizerState.depth_bias_slope_factor = options.RasterizerState.DepthBiasSlopeFactor;
            rasterizerState.enable_depth_bias = options.RasterizerState.IsEnabledDepthBias;
            rasterizerState.enable_depth_clip = options.RasterizerState.IsEnabledDepthClamp;
        }

        info.multisample_state.sample_count = GetSampleCount(options.SamplesCount);

        ref var depthStencil = ref info.depth_stencil_state;
        {
            ref var stencilBack = ref depthStencil.back_stencil_state;
            stencilBack.fail_op = (SDL_GPUStencilOp)options.DepthStencilState.BackStencilState.FailOp;
            stencilBack.pass_op = (SDL_GPUStencilOp)options.DepthStencilState.BackStencilState.PassOp;
            stencilBack.depth_fail_op = (SDL_GPUStencilOp)options.DepthStencilState.BackStencilState.DepthFailOp;
            stencilBack.compare_op = (SDL_GPUCompareOp)options.DepthStencilState.BackStencilState.CompareOp;

            ref var stencilFront = ref depthStencil.front_stencil_state;
            stencilFront.fail_op = (SDL_GPUStencilOp)options.DepthStencilState.FrontStencilState.FailOp;
            stencilFront.pass_op = (SDL_GPUStencilOp)options.DepthStencilState.FrontStencilState.PassOp;
            stencilFront.depth_fail_op = (SDL_GPUStencilOp)options.DepthStencilState.FrontStencilState.DepthFailOp;
            stencilFront.compare_op = (SDL_GPUCompareOp)options.DepthStencilState.FrontStencilState.CompareOp;

            depthStencil.compare_op = (SDL_GPUCompareOp)options.DepthStencilState.CompareOp;
            depthStencil.compare_mask = options.DepthStencilState.ReadMask;
            depthStencil.write_mask = options.DepthStencilState.WriteMask;
            depthStencil.enable_depth_test = options.DepthStencilState.IsEnabledDepthTest;
            depthStencil.enable_depth_write = options.DepthStencilState.IsEnabledDepthWrite;
            depthStencil.enable_stencil_test = options.DepthStencilState.IsEnabledStencilTest;
        }

        ref var targetInfo = ref info.target_info;
        {
            targetInfo.num_color_targets = (uint)options.ColorRenderTargets.Length;
            var colorTargetDescriptions =
                stackalloc SDL_GPUColorTargetDescription[options.ColorRenderTargets.Length];
            for (var i = 0; i < options.ColorRenderTargets.Length; i++)
            {
                ref var colorTargetTo = ref colorTargetDescriptions[i];
                var colorTargetFrom = options.ColorRenderTargets[i];
                colorTargetTo.format = (SDL_GPUTextureFormat)colorTargetFrom.Format;

                ref var blendStateTo = ref colorTargetTo.blend_state;
                var blendStateFrom = colorTargetFrom.BlendState;
                blendStateTo.src_color_blendfactor = (SDL_GPUBlendFactor)blendStateFrom.SourceColorBlendFactor;
                blendStateTo.dst_color_blendfactor = (SDL_GPUBlendFactor)blendStateFrom.DestinationColorBlendFactor;
                blendStateTo.color_blend_op = blendStateFrom.ColorBlendOp;
                blendStateTo.src_alpha_blendfactor = (SDL_GPUBlendFactor)blendStateFrom.SourceAlphaBlendFactor;
                blendStateTo.dst_alpha_blendfactor = (SDL_GPUBlendFactor)blendStateFrom.DestinationAlphaBlendFactor;
                blendStateTo.alpha_blend_op = blendStateFrom.AlphaBlendOp;
                blendStateTo.color_write_mask = blendStateFrom.ColorWriteMask;
                blendStateTo.enable_blend = blendStateFrom.IsEnabledBlend;
                blendStateTo.enable_color_write_mask = blendStateFrom.IsEnabledColorWriteMask;
            }

            targetInfo.color_target_descriptions = colorTargetDescriptions;
            targetInfo.num_color_targets = (uint)options.ColorRenderTargets.Length;
            targetInfo.depth_stencil_format = (SDL_GPUTextureFormat)options.DepthStencilRenderTargetFormat;
            targetInfo.has_depth_stencil_target = options.IsEnabledDepthStencilRenderTarget;
        }

        var description = new GpuGraphicsPipelineDescription(in info);
        var handle = SDL_CreateGPUGraphicsPipeline(HandleTyped, &info);
        if (handle == null)
        {
            description.Dispose();
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUGraphicsPipeline));
        }

        var pipeline = new GpuGraphicsPipeline(this, handle, description, options.VertexShader, options.FragmentShader);
        _pipelines.Add(pipeline);
        return pipeline;
    }

    public Result<GpuDataBuffer> CreateDataBuffer<TElement>(
        int elementCount,
        string? name = null,
        GpuDataBufferUsages usages = GpuDataBufferUsages.Vertex)
        where TElement : unmanaged
    {
        var bufferCreateInfo = default(SDL_GPUBufferCreateInfo);
        if ((usages & GpuDataBufferUsages.Vertex) != 0)
        {
            bufferCreateInfo.usage |= SDL_GPU_BUFFERUSAGE_VERTEX;
        }

        if ((usages & GpuDataBufferUsages.Index) != 0)
        {
            bufferCreateInfo.usage |= SDL_GPU_BUFFERUSAGE_INDEX;
        }

        if ((usages & GpuDataBufferUsages.GraphicsStorageRead) != 0)
        {
            bufferCreateInfo.usage |= SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ;
        }

        if ((usages & GpuDataBufferUsages.ComputeStorageRead) != 0)
        {
            bufferCreateInfo.usage |= SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_READ;
        }

        if ((usages & GpuDataBufferUsages.ComputeStorageWrite) != 0)
        {
            bufferCreateInfo.usage |= SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_WRITE;
        }

        if ((usages & GpuDataBufferUsages.Indirect) != 0)
        {
            bufferCreateInfo.usage |= SDL_GPU_BUFFERUSAGE_INDIRECT;
        }

        bufferCreateInfo.size = (uint)(sizeof(TElement) * elementCount);
        var handle = SDL_CreateGPUBuffer(HandleTyped, &bufferCreateInfo);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUBuffer));
        }

        var buffer = new GpuDataBuffer(this, handle);

        if (name != null)
        {
            var allocator = Allocator;
            allocator.Reset();
            var nameCString = allocator.AllocateCString(name);
            SDL_SetGPUBufferName(HandleTyped, handle, nameCString);
            allocator.Reset();
        }

        return buffer;
    }

    public Result<GpuTransferBuffer> CreateUploadTransferBuffer(int size)
    {
        return CreateTransferBuffer(SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, size);
    }

    public Result<GpuTransferBuffer> CreateDownloadTransferBuffer(int size)
    {
        return CreateTransferBuffer(SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, size);
    }

    public bool IsTextureFormatSupported(
        GpuTextureFormat format,
        GpuTextureType type,
        GpuTextureUsages usages)
    {
        return SDL_GPUTextureSupportsFormat(
            HandleTyped,
            (SDL_GPUTextureFormat)format,
            (SDL_GPUTextureType)type,
            (uint)usages);
    }

    public bool IsSamplesCountSupported(GpuTextureFormat format, int samplesCount)
    {
        return SDL_GPUTextureSupportsSampleCount(HandleTyped, (SDL_GPUTextureFormat)format, GetSampleCount(samplesCount));
    }

    public Result<GpuTexture> CreateTexture(GpuTextureOptions options)
    {
        var textureCreateInfo = default(SDL_GPUTextureCreateInfo);
        textureCreateInfo.type = (SDL_GPUTextureType)options.Type;
        textureCreateInfo.width = (uint)options.Width;
        textureCreateInfo.height = (uint)options.Height;
        textureCreateInfo.layer_count_or_depth = (uint)options.LayersCountOrDepth;
        textureCreateInfo.num_levels = (uint)options.MipmapLevelsCount;
        textureCreateInfo.format = (SDL_GPUTextureFormat)options.Format;
        textureCreateInfo.usage = (uint)options.Usage;

        textureCreateInfo.sample_count = GetSampleCount(options.SamplesCount);

        var handle = SDL_CreateGPUTexture(HandleTyped, &textureCreateInfo);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUTexture));
        }

        var texture = new GpuTexture(
            this,
            handle,
            options.Type,
            options.Format,
            options.Width,
            options.Height,
            options.LayersCountOrDepth,
            options.MipmapLevelsCount,
            options.SamplesCount,
            options.Usage);

        if (options.Name != null)
        {
            var nameCString = options.Allocator.AllocateCString(options.Name);
            SDL_SetGPUTextureName(HandleTyped, handle, nameCString);
        }

        return texture;
    }

    public Result<GpuSampler> CreateSampler(GpuSamplerOptions options)
    {
        var samplerCreateInfo = default(SDL_GPUSamplerCreateInfo);
        samplerCreateInfo.min_filter = (SDL_GPUFilter)options.MinificationFilterMode;
        samplerCreateInfo.mag_filter = (SDL_GPUFilter)options.MagnificationFilterMode;
        samplerCreateInfo.mipmap_mode = (SDL_GPUSamplerMipmapMode)options.MipMapMode;
        samplerCreateInfo.address_mode_u = (SDL_GPUSamplerAddressMode)options.AddressModeU;
        samplerCreateInfo.address_mode_v = (SDL_GPUSamplerAddressMode)options.AddressModeV;
        samplerCreateInfo.address_mode_w = (SDL_GPUSamplerAddressMode)options.AddressModeW;
        samplerCreateInfo.mip_lod_bias = 0.0f;
        samplerCreateInfo.max_anisotropy = options.MaximumAnisotropy;
        samplerCreateInfo.compare_op = (SDL_GPUCompareOp)options.DepthCompareOp;
        samplerCreateInfo.min_lod = options.MinimumLevelOfDetailClamp;
        samplerCreateInfo.max_lod = options.MaximumLevelOfDetailClamp;
        samplerCreateInfo.enable_anisotropy = options.IsEnabledAnisotropy;
        samplerCreateInfo.enable_compare = options.IsEnabledDepthCompare;

        var handle = SDL_CreateGPUSampler(HandleTyped, &samplerCreateInfo);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUSampler));
        }

        return new GpuSampler(this, handle);
    }

    internal void EndRenderPassTryInternal(GpuRenderPass renderPass)
    {
        if (renderPass.Handle == null)
        {
            return;
        }

        _ = renderPass.CommandBuffer.CheckNotSubmitted("GpuRenderPass.End");

        var handle = renderPass.Handle;
        renderPass.Handle = null;
        renderPass.CommandBuffer = null!;
        SDL_EndGPURenderPass(handle);
    }

    internal void EndComputePassTryInternal(GpuComputePass computePass)
    {
        if (computePass.Handle == null)
        {
            return;
        }

        _ = computePass.CommandBuffer.CheckNotSubmitted("GpuComputePass.End");

        var handle = computePass.Handle;
        computePass.Handle = null;
        computePass.CommandBuffer = null!;
        SDL_EndGPUComputePass(handle);
    }

    protected override void Dispose(bool isDisposing)
    {
        EndFrameCaptures();
        Uploads.Dispose();
        PoolRenderPass.Dispose();
        PoolComputePass.Dispose();
        _poolCommandBuffer.Dispose();

        SDL_DestroyGPUDevice(HandleTyped);

        base.Dispose(isDisposing);

        Allocator.Dispose();
    }

    private static Result<GpuDriver> GetDriver(SDL_GPUDevice* handle)
    {
        var driverNameC = SDL_GetGPUDeviceDriver(handle);
        if (driverNameC.IsNull)
        {
            return Error.NativeFunctionFailed(nameof(SDL_GetGPUDeviceDriver));
        }

        var driverName = CString.ToString(driverNameC);
        return driverName switch
        {
            "vulkan" => GpuDriver.Vulkan,
            "direct3d12" => GpuDriver.DirectX12,
            "metal" => GpuDriver.Metal,
            _ => new Error(ErrorCode.NotSupported, $"DNA Engine doesn't support the GPU driver '{driverName}'.")
        };
    }

    private static SDL_GPUSampleCount FailSampleCount(int samplesCount)
    {
        if (Checks.IsEnabled)
        {
            Checks.Fail($"A GPU texture has 1, 2, 4 or 8 samples, not {samplesCount}.");
        }

        return SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
    }

    private static SDL_GPUSampleCount GetSampleCount(int samplesCount)
    {
        return samplesCount switch
        {
            0 or 1 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1,
            2 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_2,
            4 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_4,
            8 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_8,
            _ => FailSampleCount(samplesCount)
        };
    }

    private Result<GpuTransferBuffer> CreateTransferBuffer(SDL_GPUTransferBufferUsage usage, int size)
    {
        var transferBufferCreateInfo = default(SDL_GPUTransferBufferCreateInfo);
        transferBufferCreateInfo.usage = usage;
        transferBufferCreateInfo.size = (uint)size;
        var handle = SDL_CreateGPUTransferBuffer(HandleTyped, &transferBufferCreateInfo);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUTransferBuffer));
        }

        return new GpuTransferBuffer(this, handle, size);
    }
}
