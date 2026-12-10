// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class GpuDevice
{
    private readonly List<GpuGraphicsShader> _assetGraphicsShaders = [];
    private readonly List<GpuComputeShader> _assetComputeShaders = [];
    private readonly List<GpuGraphicsPipeline> _pipelines = [];

    public Result<GpuGraphicsShader> LoadGraphicsShader(string name, GpuGraphicsShaderStage stage)
    {
        var file = ReadShaderAsset(name);
        if (file.IsError)
        {
            return file.Error;
        }

        var handle = CreateGraphicsShaderHandle(name, file.Value, stage);
        if (handle.IsError)
        {
            return handle.Error;
        }

        var shader = new GpuGraphicsShader(this, (SDL_GPUShader*)handle.Value.Pointer, handle.Value.Format, stage, name, handle.Value.UniformSizes);
        _assetGraphicsShaders.Add(shader);
        return shader;
    }

    public Result<GpuComputeShader> LoadComputeShader(string name)
    {
        var file = ReadShaderAsset(name);
        if (file.IsError)
        {
            return file.Error;
        }

        var handle = CreateComputeShaderHandle(name, file.Value);
        if (handle.IsError)
        {
            return handle.Error;
        }

        var shader = new GpuComputeShader(this, (SDL_GPUComputePipeline*)handle.Value.Pointer, name, handle.Value.UniformSizes);
        _assetComputeShaders.Add(shader);
        return shader;
    }

    public Result<GpuGraphicsShader> CreateGraphicsShader(
        string name,
        byte[] cookedShader,
        GpuGraphicsShaderStage stage)
    {
        var file = ReadShader(name, cookedShader);
        if (file.IsError)
        {
            return file.Error;
        }

        var handle = CreateGraphicsShaderHandle(name, file.Value, stage);
        if (handle.IsError)
        {
            return handle.Error;
        }

        return new GpuGraphicsShader(this, (SDL_GPUShader*)handle.Value.Pointer, handle.Value.Format, stage, uniformSizes: handle.Value.UniformSizes);
    }

    public Result<GpuComputeShader> CreateComputeShader(string name, byte[] cookedShader)
    {
        var file = ReadShader(name, cookedShader);
        if (file.IsError)
        {
            return file.Error;
        }

        var handle = CreateComputeShaderHandle(name, file.Value);
        if (handle.IsError)
        {
            return handle.Error;
        }

        return new GpuComputeShader(this, (SDL_GPUComputePipeline*)handle.Value.Pointer, uniformSizes: handle.Value.UniformSizes);
    }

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
        if (!ReadShaderAsset(name).TryGetValue(out var file))
        {
            return false;
        }

        foreach (var shader in graphicsShaders)
        {
            if (!CreateGraphicsShaderHandle(name, file, shader.Stage).TryGetValue(out var handle))
            {
                return false;
            }

            graphicsHandles.Add((handle.Pointer, handle.UniformSizes));
        }

        for (var i = 0; i < computeShaderCount; i++)
        {
            if (!CreateComputeShaderHandle(name, file).TryGetValue(out var handle))
            {
                return false;
            }

            computeHandles.Add((handle.Pointer, handle.UniformSizes));
        }

        return true;
    }

    private Result<ShaderHandle> CreateGraphicsShaderHandle(
        string name,
        ShaderFile file,
        GpuGraphicsShaderStage stage)
    {
        var fileStage = stage == GpuGraphicsShaderStage.Vertex ? ShaderFileStage.Vertex : ShaderFileStage.Fragment;
        var stageCode = GetCode(name, file, fileStage);
        if (stageCode.IsError)
        {
            return stageCode.Error;
        }

        var (shader, code) = stageCode.Value;
        var format = (GpuShaderFormats)code.Format;
        var info = default(SDL_GPUShaderCreateInfo);
        info.format = (SDL_GPUShaderFormat)(uint)format;
        info.stage = (SDL_GPUShaderStage)stage;
        info.num_samplers = shader.Counts.Samplers;
        info.num_storage_textures = shader.Counts.StorageTextures;
        info.num_storage_buffers = shader.Counts.StorageBuffers;
        info.num_uniform_buffers = shader.Counts.UniformBuffers;
        SDL_GPUShader* handle;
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
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUShader));
        }

        return new ShaderHandle((IntPtr)handle, format, [.. shader.UniformSizes]);
    }

    private Result<ShaderHandle> CreateComputeShaderHandle(string name, ShaderFile file)
    {
        var stageCode = GetCode(name, file, ShaderFileStage.Compute);
        if (stageCode.IsError)
        {
            return stageCode.Error;
        }

        var (shader, code) = stageCode.Value;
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
        SDL_GPUComputePipeline* handle;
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
            return Error.NativeFunctionFailed(nameof(SDL_CreateGPUComputePipeline));
        }

        return new ShaderHandle((IntPtr)handle, (GpuShaderFormats)code.Format, [.. shader.UniformSizes]);
    }

    private Result<ShaderFile> ReadShader(string name, byte[] cookedShader)
    {
        return ShaderFile.TryRead(cookedShader, out var file, out var error)
            ? file
            : FailShaderLoad(name, new Error(ErrorCode.FileDamaged, error));
    }

    private Result<ShaderFile> ReadShaderAsset(string name)
    {
        var bytes = Application.Current.Assets.ReadFile(name + ShaderFile.Extension);
        return bytes.IsError ? FailShaderLoad(name, bytes.Error) : ReadShader(name, bytes.Value);
    }

    private Result<(ShaderFile.Stage Stage, ShaderFile.Code Code)> GetCode(
        string name,
        ShaderFile file,
        ShaderFileStage kind)
    {
        var stage = file.Stages.FirstOrDefault(stage => stage.Kind == kind);
        if (stage == null)
        {
            return FailShaderLoad(name, new Error(ErrorCode.NotSupported, $"The shader {name} has no {kind}Main function."));
        }

        var supportedFormats = SupportedShaderFormats;
        var code = stage.Codes.FirstOrDefault(code => (supportedFormats & (GpuShaderFormats)code.Format) != 0);
        if (code == null)
        {
            return FailShaderLoad(name, new Error(ErrorCode.NotSupported, $"The shader {name} has no code that the {Driver} driver accepts."));
        }

        return (stage, code);
    }

    private Error FailShaderLoad(string name, Error error)
    {
        LogShaderLoadFailed(name, error.Message);
        return error;
    }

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

    internal void CheckUniformSizes(GpuComputeShader shader, ReadOnlySpan<int> sizes)
    {
        if (!shader.IsUniformSizeErrorLogged)
        {
            shader.IsUniformSizeErrorLogged = !CheckUniformSizes(shader.AssetName, ShaderFileStage.Compute, shader.UniformSizes, sizes);
        }
    }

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
            if (sizes[slot] != 0 && pushedSizes[slot] != 0 && !IsUniformSizeRight(pushedSizes[slot], sizes[slot]))
            {
                LogUniformSizeWrong(assetName ?? "(not an asset)", stage, slot, sizes[slot], pushedSizes[slot]);
                isRight = false;
            }
        }

        return isRight;
    }

    private readonly record struct ShaderHandle(
        IntPtr Pointer,
        GpuShaderFormats Format,
        int[] UniformSizes);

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
