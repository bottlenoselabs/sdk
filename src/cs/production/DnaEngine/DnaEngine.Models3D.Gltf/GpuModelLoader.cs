// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

// Disposing: the rules don't see that GpuModelResources owns what's added to it, and that the loaded model owns that
#pragma warning disable CA1001, CA2000

/// <summary>
///     Reads .glb files and copies them to the GPU.
/// </summary>
internal sealed partial class GpuModelLoader
{
    private readonly GpuDevice _device;
    private readonly GltfModel _source;
    private readonly string _name;
    private readonly GpuModelResources _resources;
    private readonly Dictionary<(int Image, bool IsSrgb), GpuTexture> _textures = [];
    private readonly Dictionary<GltfSampler, GpuSampler> _samplers = [];

    private GpuModelLoader(
        GpuDevice device,
        GltfModel source,
        string name)
    {
        _device = device;
        _source = source;
        _name = name;
        _resources = new GpuModelResources(source);
    }

    /// <summary>
    ///     Attempts to read a model from the cooked assets and copy it to the GPU. If it fails, the reason is logged.
    /// </summary>
    public static bool TryLoad(
        GpuDevice device,
        Assets assets,
        ILogger logger,
        string path,
        [NotNullWhen(true)] out GpuModelResources? resources)
    {
        resources = null;
        try
        {
            var source = GltfReader.Read(File.ReadAllBytes(assets.GetFullPath(path)));
            var loader = new GpuModelLoader(device, source, Path.GetFileName(path));
            if (!loader.TryCreate())
            {
                LogLoadFailed(logger, path, "its data couldn't be copied to the GPU");
                return false;
            }

            if (!source.Ignored.IsEmpty)
            {
                LogPartlyLoaded(logger, path, string.Join(", ", source.Ignored));
            }

            resources = loader._resources;
            return true;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            LogLoadFailed(logger, path, $"{exception.Message} Cook the assets with Assetyard: assetyard cook");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            LogLoadFailed(logger, path, exception.Message);
        }

        return false;
    }

    private bool TryCreate()
    {
        var isCreated = false;
        var commandBuffer = _device.GetCommandBuffer();
        try
        {
            isCreated = TryCreateBuffers(commandBuffer) && TryCreateTextures(commandBuffer);
            return isCreated;
        }
        finally
        {
            // Also when it failed: a command buffer can't be left unused, and what it copied to is released after it
            commandBuffer.Submit();
            if (!isCreated)
            {
                _resources.Dispose();
            }
        }
    }

    private bool TryCreateBuffers(GpuCommandBuffer commandBuffer)
    {
        var vertexSize = checked(_resources.VertexCount * Marshal.SizeOf<GpuModelVertex>());
        var indexSize = checked(_resources.IndexCount * sizeof(uint));
        if (!_device.TryCreateDataBuffer<GpuModelVertex>(_resources.VertexCount, out var vertexBuffer, _name))
        {
            return false;
        }

        _resources.Add(vertexBuffer);
        _resources.VertexBuffer = vertexBuffer;
        if (!_device.TryCreateDataBuffer<uint>(_resources.IndexCount, out var indexBuffer, _name, GpuDataBufferUsages.Index))
        {
            return false;
        }

        _resources.Add(indexBuffer);
        _resources.IndexBuffer = indexBuffer;
        if (!_device.TryCreateUploadTransferBuffer(checked(vertexSize + indexSize), out var transferBuffer))
        {
            return false;
        }

        using (transferBuffer)
        {
            var destination = transferBuffer.MapAsSpan();
            if (destination.IsEmpty)
            {
                return false;
            }

            Copy(_source.VertexArrays, destination);
            Copy(_source.IndexArrays, destination[vertexSize..]);
            transferBuffer.Unmap();
            using var copyPass = commandBuffer.BeginCopyPass();
            copyPass.UploadToDataBuffer(transferBuffer, 0, vertexBuffer, 0, vertexSize);
            copyPass.UploadToDataBuffer(transferBuffer, vertexSize, indexBuffer, 0, indexSize);
            copyPass.End();
            return true;
        }
    }

    private static void Copy<T>(ImmutableArray<T[]> arrays, Span<byte> destination)
        where T : unmanaged
    {
        foreach (var array in arrays)
        {
            var source = MemoryMarshal.AsBytes(array.AsSpan());
            source.CopyTo(destination);
            destination = destination[source.Length..];
        }
    }

    private bool TryCreateTextures(GpuCommandBuffer commandBuffer)
    {
        // For materials without a texture: white changes nothing when it's multiplied, and this normal points straight up
        if (!TryCreateTexture(commandBuffer, "White", 1, 1, false, pixels => pixels.Fill(255), out var white) ||
            !TryCreateTexture(commandBuffer, "Flat", 1, 1, false, pixels => ((ReadOnlySpan<byte>)[128, 128, 255, 255]).CopyTo(pixels), out var flat) ||
            !TryGetSampler(GltfReader.DefaultSampler, out var sampler))
        {
            return false;
        }

        var whiteTexture = new GpuModelTexture(white, sampler);
        var flatTexture = new GpuModelTexture(flat, sampler);
        foreach (var material in _source.Materials)
        {
            var sources = material.Sources;
            if (!TryGetTexture(commandBuffer, sources.BaseColor, true, whiteTexture, out var baseColor) ||
                !TryGetTexture(commandBuffer, sources.MetallicRoughness, false, whiteTexture, out var metallicRoughness) ||
                !TryGetTexture(commandBuffer, sources.Emissive, true, whiteTexture, out var emissive) ||
                !TryGetTexture(commandBuffer, sources.Normal, false, flatTexture, out var normal) ||
                !TryGetTexture(commandBuffer, sources.Occlusion, false, whiteTexture, out var occlusion))
            {
                return false;
            }

            material.BaseColorTexture = baseColor;
            material.MetallicRoughnessTexture = metallicRoughness;
            material.EmissiveTexture = emissive;
            material.NormalTexture = normal;
            material.OcclusionTexture = occlusion;
        }

        return true;
    }

    private bool TryGetTexture(
        GpuCommandBuffer commandBuffer,
        GltfTexture? source,
        bool isSrgb,
        GpuModelTexture defaultTexture,
        [NotNullWhen(true)] out GpuModelTexture? result)
    {
        result = defaultTexture;
        if (source == null)
        {
            return true;
        }

        result = null;
        if (!_textures.TryGetValue((source.Image, isSrgb), out var texture))
        {
            if (!TryCreateTexture(commandBuffer, _source.Images[source.Image], isSrgb, out texture))
            {
                return false;
            }

            _textures.Add((source.Image, isSrgb), texture);
        }

        if (!TryGetSampler(source.Sampler, out var sampler))
        {
            return false;
        }

        result = new GpuModelTexture(texture, sampler);
        return true;
    }

    // A texture that Assetyard compressed, with its mipmaps, as it is; or a PNG or JPEG image, decoded, and with mipmaps that the GPU makes
    private bool TryCreateTexture(
        GpuCommandBuffer commandBuffer,
        GltfImage image,
        bool isSrgb,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        if (image.IsCookedTexture)
        {
            if (!_device.TryCreateTexture(image.Name, image.File.ToArray(), out texture, commandBuffer, isSrgb))
            {
                return false;
            }

            _resources.Add(texture);
            return true;
        }

        var (width, height) = GltfImageDecoder.GetSize(image);
        return TryCreateTexture(commandBuffer, image.Name, width, height, isSrgb, pixels => GltfImageDecoder.Decode(image, width, height, pixels), out texture);
    }

    private bool TryCreateTexture(
        GpuCommandBuffer commandBuffer,
        string name,
        int width,
        int height,
        bool isSrgb,
        Action<Span<byte>> write,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        using var options = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = isSrgb ? GpuTextureFormat.R8G8B8A8_UNORM_SRGB : GpuTextureFormat.R8G8B8A8_UNORM,
            // SDL makes mipmaps by drawing to them
            Usage = GpuTextureUsages.Sampler | GpuTextureUsages.ColorRenderTarget,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = BitOperations.Log2((uint)Math.Max(width, height)) + 1
        };
        if (!_device.TryCreateTexture(options, out texture))
        {
            return false;
        }

        _resources.Add(texture);
        if (!_device.TryCreateUploadTransferBuffer(checked(width * height * 4), out var transferBuffer))
        {
            return false;
        }

        using (transferBuffer)
        {
            var destination = transferBuffer.MapAsSpan();
            if (destination.IsEmpty)
            {
                return false;
            }

            try
            {
                write(destination);
            }
            finally
            {
                transferBuffer.Unmap();
            }

            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToTexture(transferBuffer, 0, texture, width, height);
                copyPass.End();
            }

            if (options.MipmapLevelsCount > 1)
            {
                commandBuffer.GenerateMipmaps(texture);
            }

            return true;
        }
    }

    private bool TryGetSampler(GltfSampler source, [NotNullWhen(true)] out GpuSampler? sampler)
    {
        if (_samplers.TryGetValue(source, out sampler))
        {
            return true;
        }

        using var options = new GpuSamplerOptions
        {
            MagnificationFilterMode = source.Magnification,
            MinificationFilterMode = source.Minification,
            MipMapMode = source.Mipmap,
            AddressModeU = source.AddressU,
            AddressModeV = source.AddressV,
            MaximumLevelOfDetailClamp = source.HasMipmaps ? 1000 : 0
        };
        if (!_device.TryCreateSampler(options, out sampler))
        {
            return false;
        }

        _resources.Add(sampler);
        _samplers.Add(source, sampler);
        return true;
    }

    [LoggerMessage(LogEventId.ModelLoadFailed, LogLevel.Error, "Loading the model {Path} failed: {Reason}")]
    private static partial void LogLoadFailed(
        ILogger logger,
        string path,
        string reason);

    [LoggerMessage(LogEventId.ModelPartlyLoaded, LogLevel.Warning, "The model {Path} has {Ignored}, which aren't loaded")]
    private static partial void LogPartlyLoaded(
        ILogger logger,
        string path,
        string ignored);
}
