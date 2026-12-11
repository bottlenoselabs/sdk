// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

#pragma warning disable CA1001, CA2000

internal sealed partial class GpuModelLoader
{
    private static readonly GpuModelImage White = new(null, 1, 1, new byte[] { 255, 255, 255, 255 });
    private static readonly GpuModelImage Flat = new(null, 1, 1, new byte[] { 128, 128, 255, 255 });

    private readonly GpuDevice _device;
    private readonly GpuModelSource _source;
    private readonly string _name;
    private readonly GpuModelData _data;
    private readonly List<(GpuTexture Texture, GpuModelImage Image)> _textureUploads = [];
    private readonly Dictionary<(int Image, bool IsSrgb), GpuTexture> _textures = [];
    private readonly Dictionary<GltfSampler, GpuSampler> _samplers = [];

    private GpuModelLoader(
        GpuDevice device,
        GpuModelSource source,
        GpuModelData data)
    {
        _device = device;
        _source = source;
        _name = Path.GetFileName(data.AssetPath);
        _data = data;
    }

    public static LoadJob<GpuModel> LoadAsJob(GpuDevice device, string path)
    {
        var application = Application.Current;
        var readJob = application.Jobs.Background.Schedule<ReadModelJob, Result<GpuModelSource>>(
            new ReadModelJob(application.Assets, path, device.SupportedTextureFormats));
        var createJob = application.Jobs.MainThread.Schedule<CreateModelJob, Result<Loaded<GpuModel>>>(
            new CreateModelJob(device, path, readJob), readJob);
        return new LoadJob<GpuModel>(createJob);
    }

    public static Result<GpuModelSource> Read(
        Assets assets,
        string path,
        GpuTextureFormatSupport formats)
    {
        var fileResult = assets.ReadFile(path);
        if (!fileResult.TryGetValue(out var file))
        {
            return fileResult.Error;
        }

        if (!GltfReader.TryRead(file, out var model, out var error))
        {
            return new Error(ErrorCode.FileDamaged, error);
        }

        var images = new GpuModelImage[model.Images.Length];
        for (var i = 0; i < images.Length; i++)
        {
            var imageResult = ReadImage(model.Images[i], formats);
            if (!imageResult.TryGetValue(out var image))
            {
                return imageResult.Error;
            }

            images[i] = image;
        }

        return new GpuModelSource(model, ToBytes(model.VertexArrays), ToBytes(model.IndexArrays), images);
    }

    public static Result<Loaded<GpuModel>> Create(
        GpuDevice device,
        string path,
        Result<GpuModelSource> read)
    {
        var application = Application.Current;
        if (!read.TryGetValue(out var source))
        {
            return Fail(application.Logger, path, read.Error);
        }

        if (device.IsDisposed)
        {
            return Fail(application.Logger, path, new Error(ErrorCode.Disposed, "Its GPU device was disposed."));
        }

        var createdResult = Create(device, application.Assets, application.Logger, source, path);
        if (!createdResult.TryGetValue(out var created))
        {
            return Fail(application.Logger, path, createdResult.Error);
        }

        return new Loaded<GpuModel>(GpuModelStore.Add(created.Data), created.UploadJob);
    }

    public static Result<GpuModelData> Load(
        GpuDevice device,
        Assets assets,
        ILogger logger,
        string path)
    {
        var readResult = Read(assets, path, device.SupportedTextureFormats);
        if (!readResult.TryGetValue(out var source))
        {
            return Fail(logger, path, readResult.Error);
        }

        var createdResult = Create(device, assets, logger, source, path);
        if (!createdResult.TryGetValue(out var created))
        {
            return Fail(logger, path, createdResult.Error);
        }

        var uploaded = created.UploadJob.Wait();
        if (uploaded.IsError)
        {
            created.Data.Release();
            return Fail(logger, path, uploaded.Error);
        }

        return created.Data;
    }

    private static Error Fail(
        ILogger logger,
        string path,
        Error error)
    {
        LogLoadFailed(logger, path, error.Message);
        return error;
    }

    private static Result<(GpuModelData Data, UploadJob UploadJob)> Create(
        GpuDevice device,
        Assets assets,
        ILogger logger,
        GpuModelSource source,
        string path)
    {
        var data = new GpuModelData(device, assets, logger, path, source.Model);
        var loader = new GpuModelLoader(device, source, data);
        var result = loader.CreateBuffers();
        if (!result.IsError)
        {
            result = loader.CreateMaterialsAndParts();
        }

        if (result.IsError)
        {
            data.Release();
            return result.Error;
        }

        if (!source.Model.Ignored.IsEmpty)
        {
            LogPartlyLoaded(logger, path, string.Join(", ", source.Model.Ignored));
        }

        return (data, loader.ScheduleUploads());
    }

    private static Result<GpuModelImage> ReadImage(GltfImage image, GpuTextureFormatSupport formats)
    {
        if (image.IsCookedTexture)
        {
            var cookedResult = Assets.ReadCookedTexture(image.File, formats);
            if (!cookedResult.TryGetValue(out var cooked))
            {
                return new Error(cookedResult.Error.Code, $"The texture {image.Name} can't be read: {cookedResult.Error.Message}");
            }

            return new GpuModelImage(cooked, cooked.Width, cooked.Height, ReadOnlyMemory<byte>.Empty);
        }

        if (!GltfImageDecoder.TryGetSize(image, out var width, out var height, out var error))
        {
            return new Error(ErrorCode.FileDamaged, error);
        }

        var pixels = new byte[width * height * 4];
        if (!GltfImageDecoder.TryDecode(image, width, height, pixels, out error))
        {
            return new Error(ErrorCode.FileDamaged, error);
        }

        return new GpuModelImage(null, width, height, pixels);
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

    private Result CreateBuffers()
    {
        var vertexBufferResult = _device.CreateDataBuffer<GpuModelVertex>(_data.VertexCount, _name);
        if (!vertexBufferResult.TryGetValue(out var vertexBuffer))
        {
            return vertexBufferResult.Error;
        }

        _data.Add(vertexBuffer);
        _data.VertexBuffer = vertexBuffer;
        var indexBufferResult = _device.CreateDataBuffer<uint>(_data.IndexCount, _name, GpuDataBufferUsages.Index);
        if (!indexBufferResult.TryGetValue(out var indexBuffer))
        {
            return indexBufferResult.Error;
        }

        _data.Add(indexBuffer);
        _data.IndexBuffer = indexBuffer;
        return Result.Success;
    }

    private UploadJob ScheduleUploads()
    {
        var uploadJob = _device.UploadJob()
            .AddBuffer(_data.VertexBuffer, _source.Vertices)
            .AddBuffer(_data.IndexBuffer, _source.Indices);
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

    private Result CreateMaterialsAndParts()
    {
        var whiteResult = CreateTexture("White", White, false);
        if (!whiteResult.TryGetValue(out var white))
        {
            return whiteResult.Error;
        }

        var flatResult = CreateTexture("Flat", Flat, false);
        if (!flatResult.TryGetValue(out var flat))
        {
            return flatResult.Error;
        }

        var samplerResult = GetSampler(GltfReader.DefaultSampler);
        if (!samplerResult.TryGetValue(out var sampler))
        {
            return samplerResult.Error;
        }

        var whiteTexture = new GpuModelTexture(white, sampler);
        var flatTexture = new GpuModelTexture(flat, sampler);
        var model = _source.Model;
        var materials = new GpuModelMaterial[model.Materials.Length];
        var materialIndices = new Dictionary<GltfMaterial, int>(materials.Length);
        for (var i = 0; i < materials.Length; i++)
        {
            var materialResult = CreateMaterial(model.Materials[i], whiteTexture, flatTexture);
            if (!materialResult.TryGetValue(out materials[i]))
            {
                return materialResult.Error;
            }

            materialIndices.Add(model.Materials[i], i);
        }

        var parts = new GpuModelPart[model.Parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var part = model.Parts[i];
            parts[i] = new GpuModelPart(
                part.Name,
                materials[materialIndices[part.Material]],
                part.Transform,
                part.FirstIndex,
                part.IndexCount,
                part.FirstJoint,
                part.FirstMorphVertex)
            {
                LevelsOfDetail = part.LevelsOfDetail,
                BoundsMin = part.BoundsMin,
                BoundsMax = part.BoundsMax
            };
        }

        _data.Materials = materials;
        _data.Parts = parts;
        return Result.Success;
    }

    private Result<GpuModelMaterial> CreateMaterial(
        GltfMaterial material,
        GpuModelTexture whiteTexture,
        GpuModelTexture flatTexture)
    {
        var sources = material.Sources;
        var baseColor = GetTexture(sources.BaseColor, true, whiteTexture);
        if (baseColor.IsError)
        {
            return baseColor.Error;
        }

        var metallicRoughness = GetTexture(sources.MetallicRoughness, false, whiteTexture);
        if (metallicRoughness.IsError)
        {
            return metallicRoughness.Error;
        }

        var emissive = GetTexture(sources.Emissive, true, whiteTexture);
        if (emissive.IsError)
        {
            return emissive.Error;
        }

        var normal = GetTexture(sources.Normal, false, flatTexture);
        if (normal.IsError)
        {
            return normal.Error;
        }

        var occlusion = GetTexture(sources.Occlusion, false, whiteTexture);
        if (occlusion.IsError)
        {
            return occlusion.Error;
        }

        return new GpuModelMaterial
        {
            Name = material.Name,
            BaseColor = material.BaseColor,
            BaseColorTexture = baseColor.Value,
            Metallic = material.Metallic,
            Roughness = material.Roughness,
            MetallicRoughnessTexture = metallicRoughness.Value,
            Emissive = material.Emissive,
            EmissiveTexture = emissive.Value,
            NormalScale = material.NormalScale,
            NormalTexture = normal.Value,
            OcclusionStrength = material.OcclusionStrength,
            OcclusionTexture = occlusion.Value,
            AlphaMode = material.AlphaMode,
            AlphaCutoff = material.AlphaCutoff,
            IsDoubleSided = material.IsDoubleSided
        };
    }

    private Result<GpuModelTexture> GetTexture(
        GltfTexture? source,
        bool isSrgb,
        GpuModelTexture defaultTexture)
    {
        if (source == null)
        {
            return defaultTexture;
        }

        if (!_textures.TryGetValue((source.Image, isSrgb), out var texture))
        {
            var textureResult = CreateTexture(_source.Model.Images[source.Image].Name, _source.Images[source.Image], isSrgb);
            if (!textureResult.TryGetValue(out texture))
            {
                return textureResult.Error;
            }

            _textures.Add((source.Image, isSrgb), texture);
        }

        var samplerResult = GetSampler(source.Sampler);
        if (!samplerResult.TryGetValue(out var sampler))
        {
            return samplerResult.Error;
        }

        return new GpuModelTexture(texture, sampler);
    }

    private Result<GpuTexture> CreateTexture(
        string name,
        GpuModelImage image,
        bool isSrgb)
    {
        var textureResult = image.Cooked != null
            ? _device.CreateTexture(name, image.Cooked, isSrgb)
            : CreatePixelTexture(name, image, isSrgb);
        if (!textureResult.TryGetValue(out var texture))
        {
            return textureResult.Error;
        }

        _data.Add(texture);
        _textureUploads.Add((texture, image));
        return texture;
    }

    private Result<GpuTexture> CreatePixelTexture(
        string name,
        GpuModelImage image,
        bool isSrgb)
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
        return _device.CreateTexture(options);
    }

    private Result<GpuSampler> GetSampler(GltfSampler source)
    {
        if (_samplers.TryGetValue(source, out var sampler))
        {
            return sampler;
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
        var samplerResult = _device.CreateSampler(options);
        if (!samplerResult.TryGetValue(out sampler))
        {
            return samplerResult.Error;
        }

        _data.Add(sampler);
        _samplers.Add(source, sampler);
        return sampler;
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
