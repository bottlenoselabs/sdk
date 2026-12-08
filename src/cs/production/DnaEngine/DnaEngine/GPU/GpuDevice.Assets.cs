// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Shaders loaded from cooked assets, and hot reload.
/// </summary>
public sealed unsafe partial class GpuDevice
{
    private readonly List<GpuGraphicsShader> _assetGraphicsShaders = [];
    private readonly List<GpuComputeShader> _assetComputeShaders = [];
    private readonly List<GpuGraphicsPipeline> _pipelines = [];

    /// <summary>
    ///     Attempts to load a vertex or fragment shader from the cooked assets, as Assetyard cooks it: a <c>.shader</c> file, with the
    ///     code for each GPU driver. With hot reload, the shader is reloaded when its asset is cooked again.
    /// </summary>
    /// <param name="name">
    ///     The shader's path relative to <see cref="Assets.Directory" />, without its extension: <c>Shaders/Sprite</c>.
    /// </param>
    /// <param name="stage">Which of the shader's stages to load.</param>
    /// <param name="shader">If successful, the shader; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryLoadGraphicsShader(
        string name,
        GpuGraphicsShaderStage stage,
        [NotNullWhen(true)] out GpuGraphicsShader? shader)
    {
        shader = null;
        if (!TryReadShaderAsset(name, out var file) ||
            !TryCreateGraphicsShaderHandle(name, file, stage, out var handle, out var format, out var uniformSizes))
        {
            return false;
        }

        shader = new GpuGraphicsShader(this, handle, format, stage, name, uniformSizes);
        _assetGraphicsShaders.Add(shader);
        return true;
    }

    /// <summary>
    ///     Attempts to load a compute shader from the cooked assets, as Assetyard cooks it: a <c>.shader</c> file, with the code for each
    ///     GPU driver. With hot reload, the shader is reloaded when its asset is cooked again.
    /// </summary>
    /// <param name="name">
    ///     The shader's path relative to <see cref="Assets.Directory" />, without its extension: <c>Shaders/Particles</c>.
    /// </param>
    /// <param name="shader">If successful, the shader; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryLoadComputeShader(string name, [NotNullWhen(true)] out GpuComputeShader? shader)
    {
        shader = null;
        if (!TryReadShaderAsset(name, out var file) || !TryCreateComputeShaderHandle(name, file, out var handle, out var uniformSizes))
        {
            return false;
        }

        shader = new GpuComputeShader(this, handle, name, uniformSizes);
        _assetComputeShaders.Add(shader);
        return true;
    }

    /// <summary>
    ///     Attempts to create a vertex or fragment shader from the contents of a <c>.shader</c> file that Assetyard cooked. For libraries
    ///     that have their shaders in their assembly; games use
    ///     <see cref="TryLoadGraphicsShader(string, GpuGraphicsShaderStage, out GpuGraphicsShader?)" />.
    /// </summary>
    /// <param name="name">What to call the shader when it fails.</param>
    /// <param name="cookedShader">The file's contents.</param>
    /// <param name="stage">Which of the shader's stages to create.</param>
    /// <param name="shader">If successful, the shader; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was created; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryCreateGraphicsShader(
        string name,
        byte[] cookedShader,
        GpuGraphicsShaderStage stage,
        [NotNullWhen(true)] out GpuGraphicsShader? shader)
    {
        shader = null;
        if (!TryReadShader(name, cookedShader, out var file) ||
            !TryCreateGraphicsShaderHandle(name, file, stage, out var handle, out var format, out var uniformSizes))
        {
            return false;
        }

        shader = new GpuGraphicsShader(this, handle, format, stage, uniformSizes: uniformSizes);
        return true;
    }

    /// <summary>
    ///     Attempts to create a compute shader from the contents of a <c>.shader</c> file that Assetyard cooked. For libraries that have their
    ///     shaders in their assembly; games use <see cref="TryLoadComputeShader(string, out GpuComputeShader?)" />.
    /// </summary>
    /// <param name="name">What to call the shader when it fails.</param>
    /// <param name="cookedShader">The file's contents.</param>
    /// <param name="shader">If successful, the shader; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was created; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryCreateComputeShader(
        string name,
        byte[] cookedShader,
        [NotNullWhen(true)] out GpuComputeShader? shader)
    {
        shader = null;
        if (!TryReadShader(name, cookedShader, out var file) || !TryCreateComputeShaderHandle(name, file, out var handle, out var uniformSizes))
        {
            return false;
        }

        shader = new GpuComputeShader(this, handle, uniformSizes: uniformSizes);
        return true;
    }

    /// <summary>
    ///     Reloads the shaders and textures whose assets changed, and creates the pipelines that use the shaders again. Called by
    ///     <see cref="Application" /> at the start of a frame, with the paths of the cooked files that changed.
    /// </summary>
    internal void ReloadAssets(IReadOnlyList<string> changedPaths)
    {
        foreach (var path in changedPaths)
        {
            if (path.EndsWith(ShaderFile.Extension, StringComparison.Ordinal))
            {
                ReloadShaders(path[..^ShaderFile.Extension.Length]);
            }
            else if (path.EndsWith(TextureFile.Extension, StringComparison.Ordinal))
            {
                ReloadTextures(path[..^TextureFile.Extension.Length]);
            }
        }
    }

    internal void UntrackAsset(GpuGraphicsShader shader)
    {
        _assetGraphicsShaders.Remove(shader);
    }

    internal void UntrackAsset(GpuComputeShader shader)
    {
        _assetComputeShaders.Remove(shader);
    }

    internal void UntrackPipeline(GpuGraphicsPipeline pipeline)
    {
        _pipelines.Remove(pipeline);
    }

    private void ReloadShaders(string name)
    {
        var graphicsShaders = _assetGraphicsShaders.Where(shader => shader.AssetName == name).ToList();
        var computeShaders = _assetComputeShaders.Where(shader => shader.AssetName == name).ToList();
        if (graphicsShaders.Count == 0 && computeShaders.Count == 0)
        {
            return;
        }

        // All of them or none: a new vertex shader may not fit the old fragment shader
        var graphicsHandles = new List<(IntPtr Handle, int[] UniformSizes)>();
        var computeHandles = new List<(IntPtr Handle, int[] UniformSizes)>();
        if (!TryCreateHandles(name, graphicsShaders, computeShaders.Count, graphicsHandles, computeHandles))
        {
            foreach (var (handle, _) in graphicsHandles)
            {
                SDL_ReleaseGPUShader(HandleTyped, (SDL_GPUShader*)handle);
            }

            foreach (var (handle, _) in computeHandles)
            {
                SDL_ReleaseGPUComputePipeline(HandleTyped, (SDL_GPUComputePipeline*)handle);
            }

            // The old shaders and their pipelines keep working
            LogShaderReloadFailed(name);
            return;
        }

        for (var i = 0; i < graphicsShaders.Count; i++)
        {
            graphicsShaders[i].ReplaceHandle((SDL_GPUShader*)graphicsHandles[i].Handle, graphicsHandles[i].UniformSizes);
        }

        for (var i = 0; i < computeShaders.Count; i++)
        {
            computeShaders[i].ReplaceHandle((SDL_GPUComputePipeline*)computeHandles[i].Handle, computeHandles[i].UniformSizes);
        }

        var rebuiltCount = 0;
        foreach (var pipeline in _pipelines.Where(pipeline =>
                     graphicsShaders.Contains(pipeline.VertexShader) || graphicsShaders.Contains(pipeline.FragmentShader)))
        {
            if (pipeline.TryRebuild())
            {
                rebuiltCount++;
            }
            else
            {
                Error.NativeFunctionFailed(nameof(SDL_CreateGPUGraphicsPipeline));
                LogPipelineRebuildFailed(name);
            }
        }

        LogShaderReloaded(name, rebuiltCount);
    }

    private bool TryCreateHandles(
        string name,
        List<GpuGraphicsShader> graphicsShaders,
        int computeShaderCount,
        List<(IntPtr Handle, int[] UniformSizes)> graphicsHandles,
        List<(IntPtr Handle, int[] UniformSizes)> computeHandles)
    {
        if (!TryReadShaderAsset(name, out var file))
        {
            return false;
        }

        foreach (var shader in graphicsShaders)
        {
            if (!TryCreateGraphicsShaderHandle(name, file, shader.Stage, out var handle, out _, out var uniformSizes))
            {
                return false;
            }

            graphicsHandles.Add(((IntPtr)handle, uniformSizes));
        }

        for (var i = 0; i < computeShaderCount; i++)
        {
            if (!TryCreateComputeShaderHandle(name, file, out var handle, out var uniformSizes))
            {
                return false;
            }

            computeHandles.Add(((IntPtr)handle, uniformSizes));
        }

        return true;
    }

    private bool TryCreateGraphicsShaderHandle(
        string name,
        ShaderFile file,
        GpuGraphicsShaderStage stage,
        out SDL_GPUShader* handle,
        out GpuShaderFormats format,
        out int[] uniformSizes)
    {
        handle = null;
        uniformSizes = [];
        format = GpuShaderFormats.None;
        var fileStage = stage == GpuGraphicsShaderStage.Vertex ? ShaderFileStage.Vertex : ShaderFileStage.Fragment;
        if (!TryGetCode(name, file, fileStage, out var shader, out var code))
        {
            return false;
        }

        format = (GpuShaderFormats)code.Format;
        uniformSizes = [.. shader.UniformSizes];
        var info = default(SDL_GPUShaderCreateInfo);
        info.format = (SDL_GPUShaderFormat)(uint)format;
        info.stage = (SDL_GPUShaderStage)stage;
        info.num_samplers = shader.Counts.Samplers;
        info.num_storage_textures = shader.Counts.StorageTextures;
        info.num_storage_buffers = shader.Counts.StorageBuffers;
        info.num_uniform_buffers = shader.Counts.UniformBuffers;
        fixed (byte* codePointer = code.Data.Span)
        {
            info.code = codePointer;
            info.code_size = (ulong)code.Data.Length;
            info.entrypoint = Allocator.AllocateCString(shader.EntryPoint);
            handle = SDL_CreateGPUShader(HandleTyped, &info);
            Allocator.Reset();
        }

        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateGPUShader));
            return false;
        }

        return true;
    }

    private bool TryCreateComputeShaderHandle(
        string name,
        ShaderFile file,
        out SDL_GPUComputePipeline* handle,
        out int[] uniformSizes)
    {
        handle = null;
        uniformSizes = [];
        if (!TryGetCode(name, file, ShaderFileStage.Compute, out var shader, out var code))
        {
            return false;
        }

        uniformSizes = [.. shader.UniformSizes];
        var info = default(SDL_GPUComputePipelineCreateInfo);
        info.format = (uint)code.Format;
        info.num_samplers = shader.Counts.Samplers;
        info.num_readonly_storage_textures = shader.Counts.StorageTextures;
        info.num_readonly_storage_buffers = shader.Counts.StorageBuffers;
        info.num_readwrite_storage_textures = shader.Counts.WritableStorageTextures;
        info.num_readwrite_storage_buffers = shader.Counts.WritableStorageBuffers;
        info.num_uniform_buffers = shader.Counts.UniformBuffers;
        info.threadcount_x = shader.Counts.ThreadsX;
        info.threadcount_y = shader.Counts.ThreadsY;
        info.threadcount_z = shader.Counts.ThreadsZ;
        fixed (byte* codePointer = code.Data.Span)
        {
            info.code = codePointer;
            info.code_size = (ulong)code.Data.Length;
            info.entrypoint = Allocator.AllocateCString(shader.EntryPoint);
            handle = SDL_CreateGPUComputePipeline(HandleTyped, &info);
            Allocator.Reset();
        }

        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateGPUComputePipeline));
            return false;
        }

        return true;
    }

    private bool TryReadShader(
        string name,
        byte[] cookedShader,
        [NotNullWhen(true)] out ShaderFile? file)
    {
        try
        {
            file = ShaderFile.Read(cookedShader);
            return true;
        }
        catch (InvalidDataException exception)
        {
            LogShaderLoadFailed(name, exception.Message);
            file = null;
            return false;
        }
    }

    private bool TryReadShaderAsset(string name, [NotNullWhen(true)] out ShaderFile? file)
    {
        file = null;
        try
        {
            file = ShaderFile.Read(File.ReadAllBytes(Application.Current.Assets.GetFullPath(name + ShaderFile.Extension)));
            return true;
        }
        catch (InvalidDataException exception)
        {
            LogShaderLoadFailed(name, exception.Message);
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogShaderLoadFailed(name, $"{exception.Message} Cook the assets with Assetyard: assetyard cook");
            return false;
        }
    }

    // A stage of the shader, and its code in a format that this device's driver accepts
    private bool TryGetCode(
        string name,
        ShaderFile file,
        ShaderFileStage kind,
        [NotNullWhen(true)] out ShaderFile.Stage? stage,
        [NotNullWhen(true)] out ShaderFile.Code? code)
    {
        code = null;
        stage = file.Stages.FirstOrDefault(stage => stage.Kind == kind);
        if (stage == null)
        {
            LogShaderLoadFailed(name, $"it has no {kind}Main function");
            return false;
        }

        var supportedFormats = SupportedShaderFormats;
        code = stage.Codes.FirstOrDefault(code => (supportedFormats & (GpuShaderFormats)code.Format) != 0);
        if (code == null)
        {
            LogShaderLoadFailed(name, $"it has no code that the {Driver} driver accepts");
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Logs an error when the uniform data that was pushed isn't as large as what's in the shaders' uniform buffers: what the shaders
    ///     read is then wrong. Once for a pipeline, until it's created again: hot reload can cause it, and fix it.
    /// </summary>
    internal void CheckUniformSizes(
        GpuGraphicsPipeline pipeline,
        ReadOnlySpan<int> vertexSizes,
        ReadOnlySpan<int> fragmentSizes)
    {
        if (!pipeline.IsUniformSizeErrorLogged)
        {
            pipeline.IsUniformSizeErrorLogged = !CheckUniformSizes(pipeline.VertexShader.AssetName, ShaderFileStage.Vertex, pipeline.VertexShader.UniformSizes, vertexSizes) |
                                                !CheckUniformSizes(pipeline.FragmentShader.AssetName, ShaderFileStage.Fragment, pipeline.FragmentShader.UniformSizes, fragmentSizes);
        }
    }

    /// <summary>
    ///     The same for a compute shader: once, until it's reloaded.
    /// </summary>
    internal void CheckUniformSizes(GpuComputeShader shader, ReadOnlySpan<int> sizes)
    {
        if (!shader.IsUniformSizeErrorLogged)
        {
            shader.IsUniformSizeErrorLogged = !CheckUniformSizes(shader.AssetName, ShaderFileStage.Compute, shader.UniformSizes, sizes);
        }
    }

    /// <summary>
    ///     Gets whether data of <paramref name="pushedSize" /> bytes fits a uniform buffer with <paramref name="size" /> bytes in it. It can
    ///     also have the padding that makes it a multiple of 16 bytes.
    /// </summary>
    internal static bool IsUniformSizeRight(int pushedSize, int size)
    {
        return pushedSize == size || pushedSize == (size + 15) / 16 * 16;
    }

    private bool CheckUniformSizes(
        string? assetName,
        ShaderFileStage stage,
        int[] sizes,
        ReadOnlySpan<int> pushedSizes)
    {
        var isRight = true;
        for (var slot = 0; slot < sizes.Length && slot < pushedSizes.Length; slot++)
        {
            // 0: the shader doesn't use the slot, or the data was pushed with SDL's own function
            if (sizes[slot] != 0 && pushedSizes[slot] != 0 && !IsUniformSizeRight(pushedSizes[slot], sizes[slot]))
            {
                LogUniformSizeWrong(assetName ?? "(not an asset)", stage, slot, sizes[slot], pushedSizes[slot]);
                isRight = false;
            }
        }

        return isRight;
    }

    [LoggerMessage(LogEventId.UniformSizeWrong, LogLevel.Error, "The shader {Name} reads wrong uniform data: its {Stage} stage has {Size} bytes in uniform buffer {Slot}, and the game pushed {PushedSize}. Make the C# struct the same as the shader's cbuffer")]
    private partial void LogUniformSizeWrong(
        string name,
        ShaderFileStage stage,
        int slot,
        int size,
        int pushedSize);

    [LoggerMessage(LogEventId.ShaderLoadFailed, LogLevel.Error, "Loading the shader {Name} failed: {Reason}")]
    private partial void LogShaderLoadFailed(string name, string reason);

    [LoggerMessage(LogEventId.ShaderReloaded, LogLevel.Information, "Hot reload: reloaded the shader {Name}, and created {PipelineCount} pipeline(s) with it again")]
    private partial void LogShaderReloaded(string name, int pipelineCount);

    [LoggerMessage(LogEventId.ShaderReloadFailed, LogLevel.Error, "Hot reload: reloading the shader {Name} failed; the previous one stays in use")]
    private partial void LogShaderReloadFailed(string name);

    [LoggerMessage(LogEventId.PipelineRebuildFailed, LogLevel.Error, "Hot reload: creating a pipeline again with the reloaded shader {Name} failed; the previous pipeline stays in use")]
    private partial void LogPipelineRebuildFailed(string name);
}
