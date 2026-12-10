// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

#pragma warning disable CA1001, CA2000

internal sealed partial class GpuModelLoader
{
    private static readonly GpuModelImage White = new(null, 1, 1, new byte[] { 255, 255, 255, 255 });
    private static readonly GpuModelImage Flat = new(null, 1, 1, new byte[] { 128, 128, 255, 255 });

    private readonly GpuDevice _device;
    private readonly GpuModelSource _source;
    private readonly string _name;
    private readonly GpuModelResources _resources;
    private readonly List<(GpuTexture Texture, GpuModelImage Image)> _textureUploads = [];
    private readonly Dictionary<(int Image, bool IsSrgb), GpuTexture> _textures = [];
    private readonly Dictionary<GltfSampler, GpuSampler> _samplers = [];

    private GpuModelLoader(
        GpuDevice device,
        GpuModelSource source,
        string name)
    {
        _device = device;
        _source = source;
        _name = name;
        _resources = new GpuModelResources(source.Model);
    }

    public static LoadJob<GpuModel> LoadAsJob(GpuDevice device, string path)
    {
        var application = Application.Current;
        var readJob = application.Jobs.Background.Schedule<ReadModelJob, GpuModelRead>(
            new ReadModelJob(application.Assets, path, device.SupportedTextureFormats));
        var createJob = application.Jobs.MainThread.Schedule<CreateModelJob, Loaded<GpuModel>>(
            new CreateModelJob(device, path, readJob), readJob);
        return new LoadJob<GpuModel>(createJob);
    }

    public static GpuModelRead Read(
        Assets assets,
        string path,
        GpuTextureFormatSupport formats)
    {
        var file = assets.ReadFile(path, out var error);
        if (file == null || !GltfReader.TryRead(file, out var model, out error))
        {
            return new GpuModelRead(null, error);
        }

        var images = new GpuModelImage[model.Images.Length];
        for (var i = 0; i < images.Length; i++)
        {
            if (!TryReadImage(model.Images[i], formats, out var image, out error))
            {
                return new GpuModelRead(null, error);
            }

            images[i] = image;
        }

        return new GpuModelRead(new GpuModelSource(model, ToBytes(model.VertexArrays), ToBytes(model.IndexArrays), images), null);
    }

    public static Loaded<GpuModel> Create(
        GpuDevice device,
        string path,
        GpuModelRead read)
    {
        var application = Application.Current;
        if (read.Source == null)
        {
            return Fail(application.Logger, path, read.Error ?? "it couldn't be read");
        }

        if (device.IsDisposed)
        {
            return Fail(application.Logger, path, "its GPU device was disposed");
        }

        if (!TryCreate(device, read.Source, path, application.Logger, out var resources, out var uploadJob))
        {
            return Fail(application.Logger, path, "the GPU couldn't create its buffers and textures");
        }

        return new Loaded<GpuModel>(new GpuModel(device, application.Assets, application.Logger, path, resources), uploadJob);
    }

    public static bool TryLoad(
        GpuDevice device,
        Assets assets,
        ILogger logger,
        string path,
        [NotNullWhen(true)] out GpuModelResources? resources)
    {
        resources = null;
        var read = Read(assets, path, device.SupportedTextureFormats);
        if (read.Source == null)
        {
            LogLoadFailed(logger, path, read.Error ?? "it couldn't be read");
            return false;
        }

        if (!TryCreate(device, read.Source, path, logger, out var created, out var uploadJob))
        {
            LogLoadFailed(logger, path, "the GPU couldn't create its buffers and textures");
            return false;
        }

        uploadJob.Wait();
        if (uploadJob.Error is { } error)
        {
            created.Dispose();
            LogLoadFailed(logger, path, error);
            return false;
        }

        resources = created;
        return true;
    }

    private static Loaded<GpuModel> Fail(
        ILogger logger,
        string path,
        string error)
    {
        LogLoadFailed(logger, path, error);
        return new Loaded<GpuModel>(error);
    }

    private static bool TryCreate(
        GpuDevice device,
        GpuModelSource source,
        string path,
        ILogger logger,
        [NotNullWhen(true)] out GpuModelResources? resources,
        out UploadJob uploadJob)
    {
        var loader = new GpuModelLoader(device, source, Path.GetFileName(path));
        if (!loader.TryCreateBuffers() || !loader.TryCreateTextures())
        {
            loader._resources.Dispose();
            resources = null;
            uploadJob = default;
            return false;
        }

        if (!source.Model.Ignored.IsEmpty)
        {
            LogPartlyLoaded(logger, path, string.Join(", ", source.Model.Ignored));
        }

        uploadJob = loader.ScheduleUploads();
        resources = loader._resources;
        return true;
    }

    private static bool TryReadImage(
        GltfImage image,
        GpuTextureFormatSupport formats,
        [NotNullWhen(true)] out GpuModelImage? result,
        [NotNullWhen(false)] out string? error)
    {
        result = null;
        if (image.IsCookedTexture)
        {
            var cooked = Assets.ReadCookedTexture(image.File, formats, out error);
            if (cooked == null)
            {
                error = $"The texture {image.Name} can't be read: {error}";
                return false;
            }

            result = new GpuModelImage(cooked, cooked.Width, cooked.Height, ReadOnlyMemory<byte>.Empty);
            return true;
        }

        if (!GltfImageDecoder.TryGetSize(image, out var width, out var height, out error))
        {
            return false;
        }

        var pixels = new byte[width * height * 4];
        if (!GltfImageDecoder.TryDecode(image, width, height, pixels, out error))
        {
            return false;
        }

        result = new GpuModelImage(null, width, height, pixels);
        return true;
    }

    private static byte[] ToBytes<T>(ImmutableArray<T[]> arrays)
        where T : unmanaged
    {
        var bytes = new byte[arrays.Sum(array => (long)MemoryMarshal.AsBytes(array.AsSpan()).Length)];
        var destination = bytes.AsSpan();
        foreach (var array in arrays)
        {
            var source = MemoryMarshal.AsBytes(array.AsSpan());
            source.CopyTo(destination);
            destination = destination[source.Length..];
        }

        return bytes;
    }

    private bool TryCreateBuffers()
    {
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
        return true;
    }

    private UploadJob ScheduleUploads()
    {
        var uploadJob = _device.UploadJob()
            .AddBuffer(_resources.VertexBuffer, _source.Vertices)
            .AddBuffer(_resources.IndexBuffer, _source.Indices);
        foreach (var (texture, image) in _textureUploads)
        {
            if (image.Cooked != null)
            {
                uploadJob.AddTexture(texture, image.Cooked);
            }
            else
            {
                uploadJob.AddTexture(texture, image.Pixels, isGeneratingMipmaps: texture.MipMapLevelsCount > 1);
            }
        }

        return uploadJob.Schedule();
    }

    private bool TryCreateTextures()
    {
        if (!TryCreateTexture("White", White, false, out var white) ||
            !TryCreateTexture("Flat", Flat, false, out var flat) ||
            !TryGetSampler(GltfReader.DefaultSampler, out var sampler))
        {
            return false;
        }

        var whiteTexture = new GpuModelTexture(white, sampler);
        var flatTexture = new GpuModelTexture(flat, sampler);
        foreach (var material in _source.Model.Materials)
        {
            var sources = material.Sources;
            if (!TryGetTexture(sources.BaseColor, true, whiteTexture, out var baseColor) ||
                !TryGetTexture(sources.MetallicRoughness, false, whiteTexture, out var metallicRoughness) ||
                !TryGetTexture(sources.Emissive, true, whiteTexture, out var emissive) ||
                !TryGetTexture(sources.Normal, false, flatTexture, out var normal) ||
                !TryGetTexture(sources.Occlusion, false, whiteTexture, out var occlusion))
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
            if (!TryCreateTexture(_source.Model.Images[source.Image].Name, _source.Images[source.Image], isSrgb, out texture))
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

    private bool TryCreateTexture(
        string name,
        GpuModelImage image,
        bool isSrgb,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        var isCreated = image.Cooked != null
            ? _device.TryCreateTexture(name, image.Cooked, out texture, isSrgb)
            : TryCreatePixelTexture(name, image, isSrgb, out texture);
        if (!isCreated || texture == null)
        {
            return false;
        }

        _resources.Add(texture);
        _textureUploads.Add((texture, image));
        return true;
    }

    private bool TryCreatePixelTexture(
        string name,
        GpuModelImage image,
        bool isSrgb,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        using var options = new GpuTextureOptions
        {
            Name = name,
            Type = GpuTextureType.TwoDimensional,
            Format = isSrgb ? GpuTextureFormat.R8G8B8A8_UNORM_SRGB : GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.Sampler | GpuTextureUsages.ColorRenderTarget,
            Width = image.Width,
            Height = image.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = BitOperations.Log2((uint)Math.Max(image.Width, image.Height)) + 1
        };
        return _device.TryCreateTexture(options, out texture);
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
    internal static partial void LogLoadFailed(
        ILogger logger,
        string path,
        string reason);

    [LoggerMessage(LogEventId.ModelPartlyLoaded, LogLevel.Warning, "The model {Path} has {Ignored}, which aren't loaded")]
    private static partial void LogPartlyLoaded(
        ILogger logger,
        string path,
        string ignored);
}
