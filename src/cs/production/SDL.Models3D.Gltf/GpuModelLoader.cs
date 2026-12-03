// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.SDL.Models3D.Gltf;

// Disposing on all paths: the rule doesn't see that a model owns its buffers, and that they're only created when the method succeeds
#pragma warning disable CA2000

/// <summary>
///     Reads .glb files and copies them to the GPU.
/// </summary>
internal static partial class GpuModelLoader
{
    /// <summary>
    ///     Attempts to read a model from the cooked assets and copy it to new buffers. If it fails, the reason is logged.
    /// </summary>
    public static bool TryLoad(
        GpuDevice device,
        Assets assets,
        ILogger logger,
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
            source = GltfReader.Read(File.ReadAllBytes(assets.GetFullPath(path)));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            LogLoadFailed(logger, path, $"{exception.Message} Cook the assets with Assetyard: assetyard cook");
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            LogLoadFailed(logger, path, exception.Message);
            return false;
        }

        if (!TryCreateBuffers(device, source, Path.GetFileName(path), out vertexBuffer, out indexBuffer))
        {
            LogLoadFailed(logger, path, "its data couldn't be copied to the GPU");
            return false;
        }

        if (!source.Ignored.IsEmpty)
        {
            LogPartlyLoaded(logger, path, string.Join(", ", source.Ignored));
        }

        return true;
    }

    private static bool TryCreateBuffers(
        GpuDevice device,
        GltfModel source,
        string name,
        [NotNullWhen(true)] out GpuDataBuffer? vertexBuffer,
        [NotNullWhen(true)] out GpuDataBuffer? indexBuffer)
    {
        indexBuffer = null;
        var vertices = MemoryMarshal.AsBytes(source.Vertices.AsSpan());
        var indices = MemoryMarshal.AsBytes(source.Indices.AsSpan());
        if (device.TryCreateDataBuffer<GpuModelVertex>(source.Vertices.Length, out vertexBuffer, name) &&
            device.TryCreateDataBuffer<uint>(source.Indices.Length, out indexBuffer, name, GpuDataBufferUsages.Index) &&
            device.TryCreateUploadTransferBuffer(checked(vertices.Length + indices.Length), out var transferBuffer))
        {
            using (transferBuffer)
            {
                var destination = transferBuffer.MapAsSpan();
                if (!destination.IsEmpty)
                {
                    vertices.CopyTo(destination);
                    indices.CopyTo(destination[vertices.Length..]);
                    transferBuffer.Unmap();

                    var commandBuffer = device.GetCommandBuffer();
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
    private static partial void LogLoadFailed(ILogger logger, string path, string reason);

    [LoggerMessage(LogEventId.ModelPartlyLoaded, LogLevel.Warning, "The model {Path} has {Ignored}, which aren't loaded")]
    private static partial void LogPartlyLoaded(ILogger logger, string path, string ignored);
}
