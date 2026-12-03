// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace bottlenoselabs.SDL;

/// <summary>
///     Shaders loaded from cooked assets, and hot reload.
/// </summary>
public sealed unsafe partial class GpuDevice
{
    private const string ShaderInfoExtension = ".json";

    private readonly List<GpuGraphicsShader> _assetGraphicsShaders = [];
    private readonly List<GpuComputeShader> _assetComputeShaders = [];
    private readonly List<GpuGraphicsPipeline> _pipelines = [];

    /// <summary>
    ///     Attempts to load a vertex or fragment shader from the cooked assets, as Assetyard cooks it: the code for this
    ///     device's driver (<c>.msl</c> for Metal, <c>.dxil</c> for Direct3D 12, <c>.spv</c> for Vulkan), and the resource counts
    ///     from its <c>.json</c>. With hot reload, the shader is reloaded when its asset is cooked again.
    /// </summary>
    /// <param name="name">
    ///     The shader's path relative to <see cref="Assets.Directory" />, without an extension, ending with its stage:
    ///     <c>Shaders/Sprite.vert</c> or <c>Shaders/Sprite.frag</c>.
    /// </param>
    /// <param name="shader">If successful, the shader; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryLoadGraphicsShader(string name, [NotNullWhen(true)] out GpuGraphicsShader? shader)
    {
        shader = null;
        GpuGraphicsShaderStage stage;
        if (name.EndsWith(".vert", StringComparison.Ordinal))
        {
            stage = GpuGraphicsShaderStage.Vertex;
        }
        else if (name.EndsWith(".frag", StringComparison.Ordinal))
        {
            stage = GpuGraphicsShaderStage.Fragment;
        }
        else
        {
            LogShaderLoadFailed(name, "a graphics shader's name ends with its stage, .vert or .frag");
            return false;
        }

        if (!TryCreateGraphicsShaderHandle(name, stage, out var handle, out var format))
        {
            return false;
        }

        shader = new GpuGraphicsShader(this, handle, format, stage, name);
        _assetGraphicsShaders.Add(shader);
        return true;
    }

    /// <summary>
    ///     Attempts to load a compute shader from the cooked assets, as Assetyard cooks it: the code for this device's driver, and
    ///     the resource and thread counts from its <c>.json</c>. With hot reload, the shader is reloaded when its asset is cooked
    ///     again.
    /// </summary>
    /// <param name="name">
    ///     The shader's path relative to <see cref="Assets.Directory" />, without an extension, ending with <c>.comp</c>, such as
    ///     <c>Shaders/Particles.comp</c>.
    /// </param>
    /// <param name="shader">If successful, the shader; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryLoadComputeShader(string name, [NotNullWhen(true)] out GpuComputeShader? shader)
    {
        shader = null;
        if (!name.EndsWith(".comp", StringComparison.Ordinal))
        {
            LogShaderLoadFailed(name, "a compute shader's name ends with .comp");
            return false;
        }

        if (!TryCreateComputeShaderHandle(name, out var handle))
        {
            return false;
        }

        shader = new GpuComputeShader(this, handle, name);
        _assetComputeShaders.Add(shader);
        return true;
    }

    /// <summary>
    ///     Reloads the models and shaders whose assets changed, and creates the pipelines that use them again. Called by
    ///     <see cref="Application" /> at the start of a frame, with the paths of the cooked files that changed. Assetyard writes a
    ///     shader's <c>.json</c> last, so it's the one to look for.
    /// </summary>
    internal void ReloadAssets(IReadOnlyList<string> changedPaths)
    {
        foreach (var path in changedPaths)
        {
            ReloadModels(path);
            if (!path.EndsWith(ShaderInfoExtension, StringComparison.Ordinal))
            {
                continue;
            }

            var name = path[..^ShaderInfoExtension.Length];
            foreach (var shader in _assetGraphicsShaders.Where(shader => shader.AssetName == name).ToList())
            {
                ReloadGraphicsShader(shader);
            }

            foreach (var shader in _assetComputeShaders.Where(shader => shader.AssetName == name).ToList())
            {
                if (TryCreateComputeShaderHandle(name, out var handle))
                {
                    shader.ReplaceHandle(handle);
                    LogShaderReloaded(name, 0);
                }
                else
                {
                    LogShaderReloadFailed(name);
                }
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

    private void ReloadGraphicsShader(GpuGraphicsShader shader)
    {
        var name = shader.AssetName!;
        if (!TryCreateGraphicsShaderHandle(name, shader.Stage, out var handle, out _))
        {
            // The old shader and its pipelines keep working
            LogShaderReloadFailed(name);
            return;
        }

        shader.ReplaceHandle(handle);
        var rebuiltCount = 0;
        foreach (var pipeline in _pipelines.Where(pipeline => pipeline.VertexShader == shader || pipeline.FragmentShader == shader))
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

    private bool TryCreateGraphicsShaderHandle(
        string name,
        GpuGraphicsShaderStage stage,
        out SDL_GPUShader* handle,
        out GpuShaderFormats format)
    {
        handle = null;
        if (!TryReadShaderAsset(name, out var code, out var counts, out format, out var entryPoint))
        {
            return false;
        }

        using (counts)
        {
            var root = counts.RootElement;
            var info = default(SDL_GPUShaderCreateInfo);
            info.format = (SDL_GPUShaderFormat)(uint)format;
            info.stage = (SDL_GPUShaderStage)stage;
            info.num_samplers = GetCount(root, "samplers");
            info.num_storage_textures = GetCount(root, "storage_textures");
            info.num_storage_buffers = GetCount(root, "storage_buffers");
            info.num_uniform_buffers = GetCount(root, "uniform_buffers");
            fixed (byte* codePointer = code)
            {
                info.code = codePointer;
                info.code_size = (ulong)code.Length;
                info.entrypoint = Allocator.AllocateCString(entryPoint);
                handle = SDL_CreateGPUShader(HandleTyped, &info);
                Allocator.Reset();
            }
        }

        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateGPUShader));
            return false;
        }

        return true;
    }

    private bool TryCreateComputeShaderHandle(string name, out SDL_GPUComputePipeline* handle)
    {
        handle = null;
        if (!TryReadShaderAsset(name, out var code, out var counts, out var format, out var entryPoint))
        {
            return false;
        }

        using (counts)
        {
            var root = counts.RootElement;
            var info = default(SDL_GPUComputePipelineCreateInfo);
            info.format = (uint)format;
            info.num_samplers = GetCount(root, "samplers");
            info.num_readonly_storage_textures = GetCount(root, "readonly_storage_textures");
            info.num_readonly_storage_buffers = GetCount(root, "readonly_storage_buffers");
            info.num_readwrite_storage_textures = GetCount(root, "readwrite_storage_textures");
            info.num_readwrite_storage_buffers = GetCount(root, "readwrite_storage_buffers");
            info.num_uniform_buffers = GetCount(root, "uniform_buffers");
            info.threadcount_x = GetCount(root, "threadcount_x");
            info.threadcount_y = GetCount(root, "threadcount_y");
            info.threadcount_z = GetCount(root, "threadcount_z");
            fixed (byte* codePointer = code)
            {
                info.code = codePointer;
                info.code_size = (ulong)code.Length;
                info.entrypoint = Allocator.AllocateCString(entryPoint);
                handle = SDL_CreateGPUComputePipeline(HandleTyped, &info);
                Allocator.Reset();
            }
        }

        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateGPUComputePipeline));
            return false;
        }

        return true;
    }

    // The cooked code for this device's driver, and the .json with the counts SDL needs
    private bool TryReadShaderAsset(
        string name,
        out byte[] code,
        out JsonDocument counts,
        out GpuShaderFormats format,
        out string entryPoint)
    {
        code = [];
        counts = null!;
        string extension;
        (format, extension, entryPoint) = Driver switch
        {
            GpuDriver.Metal => (GpuShaderFormats.MSL, ".msl", "main0"),
            GpuDriver.DirectX12 => (GpuShaderFormats.DXIL, ".dxil", "main"),
            _ => (GpuShaderFormats.SPIRV, ".spv", "main")
        };

        if ((SupportedShaderFormats & format) == 0)
        {
            LogShaderLoadFailed(name, $"the {Driver} driver doesn't accept {format} shaders");
            return false;
        }

        var assets = Application.Current.Assets;
        try
        {
            code = File.ReadAllBytes(assets.GetFullPath(name + extension));
            counts = JsonDocument.Parse(File.ReadAllBytes(assets.GetFullPath(name + ShaderInfoExtension)));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            LogShaderLoadFailed(name, $"{exception.Message} Cook the assets with Assetyard: assetyard cook");
            return false;
        }
    }

    private static uint GetCount(JsonElement root, string property)
    {
        return root.TryGetProperty(property, out var value) && value.TryGetUInt32(out var count) ? count : 0;
    }

    [LoggerMessage(LogEventId.ShaderLoadFailed, LogLevel.Error, "Loading the shader {Name} failed: {Reason}")]
    private partial void LogShaderLoadFailed(string name, string reason);

    [LoggerMessage(LogEventId.ShaderReloaded, LogLevel.Information, "Hot reload: reloaded the shader {Name}, and created {PipelineCount} pipeline(s) with it again")]
    private partial void LogShaderReloaded(string name, int pipelineCount);

    [LoggerMessage(LogEventId.ShaderReloadFailed, LogLevel.Error, "Hot reload: reloading the shader {Name} failed; the previous one stays in use")]
    private partial void LogShaderReloadFailed(string name);

    [LoggerMessage(LogEventId.PipelineRebuildFailed, LogLevel.Error, "Hot reload: creating a pipeline again with the reloaded shader {Name} failed; the previous pipeline stays in use")]
    private partial void LogPipelineRebuildFailed(string name);
}
