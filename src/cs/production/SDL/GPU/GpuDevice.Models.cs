// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.SDL;

// Disposing on all paths: the rule doesn't see that a model owns its buffers, and that they're only created when the method succeeds
#pragma warning disable CA2000

/// <summary>
///     3D models loaded from cooked assets, and their hot reload.
/// </summary>
public sealed unsafe partial class GpuDevice
{
    private readonly List<GpuModel> _assetModels = [];

    /// <summary>
    ///     Attempts to load a 3D model from the cooked assets: a .glb file (binary glTF), such as Assetyard cooks from a .blend file or a
    ///     .model.cs script. With hot reload, the model is reloaded when its asset is cooked again.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Loads triangles, objects, colors and UV maps. Textures, skeletons and animations aren't loaded: a model that has them is at
    ///         rest and has its materials' plain colors, and a warning is logged.
    ///     </para>
    /// </remarks>
    /// <param name="path">The model's path relative to <see cref="Assets.Directory" />, such as <c>Models/Crate.glb</c>.</param>
    /// <param name="model">If successful, the model; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the model was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryLoadModel(string path, [NotNullWhen(true)] out GpuModel? model)
    {
        ArgumentNullException.ThrowIfNull(path);

        model = null;
        if (!TryReadModelAsset(path, out var source, out var vertexBuffer, out var indexBuffer))
        {
            return false;
        }

        model = new GpuModel(this, path, source, vertexBuffer, indexBuffer);
        _assetModels.Add(model);
        return true;
    }

    internal void UntrackAsset(GpuModel model)
    {
        _assetModels.Remove(model);
    }

    private void ReloadModels(string path)
    {
        foreach (var model in _assetModels.Where(model => model.AssetPath == path))
        {
            ReloadModel(model);
        }
    }

    private void ReloadModel(GpuModel model)
    {
        if (TryReadModelAsset(model.AssetPath, out var source, out var vertexBuffer, out var indexBuffer))
        {
            model.Replace(source, vertexBuffer, indexBuffer);
            LogModelReloaded(model.AssetPath);
        }
        else
        {
            LogModelReloadFailed(model.AssetPath);
        }
    }

    private bool TryReadModelAsset(
        string path,
        [NotNullWhen(true)] out GltfModel? source,
        [NotNullWhen(true)] out GpuDataBuffer? vertexBuffer,
        [NotNullWhen(true)] out GpuDataBuffer? indexBuffer)
    {
        source = null;
        vertexBuffer = null;
        indexBuffer = null;
        try
        {
            source = GltfReader.Read(File.ReadAllBytes(Application.Current.Assets.GetFullPath(path)));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            LogModelLoadFailed(path, $"{exception.Message} Cook the assets with Assetyard: assetyard cook");
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            LogModelLoadFailed(path, exception.Message);
            return false;
        }

        if (!TryCreateModelBuffers(source, Path.GetFileName(path), out vertexBuffer, out indexBuffer))
        {
            LogModelLoadFailed(path, "its data couldn't be copied to the GPU");
            return false;
        }

        if (!source.Ignored.IsEmpty)
        {
            LogModelPartlyLoaded(path, string.Join(", ", source.Ignored));
        }

        return true;
    }

    private bool TryCreateModelBuffers(
        GltfModel source,
        string name,
        [NotNullWhen(true)] out GpuDataBuffer? vertexBuffer,
        [NotNullWhen(true)] out GpuDataBuffer? indexBuffer)
    {
        indexBuffer = null;
        var vertices = MemoryMarshal.AsBytes(source.Vertices.AsSpan());
        var indices = MemoryMarshal.AsBytes(source.Indices.AsSpan());
        if (TryCreateDataBuffer<GpuModelVertex>(source.Vertices.Length, out vertexBuffer, name) &&
            TryCreateDataBuffer<uint>(source.Indices.Length, out indexBuffer, name, GpuDataBufferUsages.Index) &&
            TryCreateUploadTransferBuffer(checked(vertices.Length + indices.Length), out var transferBuffer))
        {
            using (transferBuffer)
            {
                var destination = transferBuffer.MapAsSpan();
                if (!destination.IsEmpty)
                {
                    vertices.CopyTo(destination);
                    indices.CopyTo(destination[vertices.Length..]);
                    transferBuffer.Unmap();

                    var commandBuffer = GetCommandBuffer();
                    using (var copyPass = commandBuffer.BeginCopyPass())
                    {
                        copyPass.UploadToDataBuffer(transferBuffer, 0, vertexBuffer, 0, vertices.Length);
                        copyPass.UploadToDataBuffer(transferBuffer, vertices.Length, indexBuffer, 0, indices.Length);
                        copyPass.End();
                    }

                    commandBuffer.Submit();
                    return true;
                }
            }
        }

        vertexBuffer?.Dispose();
        indexBuffer?.Dispose();
        return false;
    }

    [LoggerMessage(LogEventId.ModelLoadFailed, LogLevel.Error, "Loading the model {Path} failed: {Reason}")]
    private partial void LogModelLoadFailed(string path, string reason);

    [LoggerMessage(LogEventId.ModelPartlyLoaded, LogLevel.Warning, "The model {Path} has {Ignored}, which aren't loaded")]
    private partial void LogModelPartlyLoaded(string path, string ignored);

    [LoggerMessage(LogEventId.ModelReloaded, LogLevel.Information, "Hot reload: reloaded the model {Path}")]
    private partial void LogModelReloaded(string path);

    [LoggerMessage(LogEventId.ModelReloadFailed, LogLevel.Error, "Hot reload: reloading the model {Path} failed; the previous one stays in use")]
    private partial void LogModelReloadFailed(string path);
}
