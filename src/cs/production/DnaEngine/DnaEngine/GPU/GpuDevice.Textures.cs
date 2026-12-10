// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed partial class GpuDevice
{
    private static readonly TextureFileFormat[] CompressedFormats =
        [TextureFileFormat.Bc4, TextureFileFormat.Bc5, TextureFileFormat.Bc7, TextureFileFormat.Bc7Srgb];

    private readonly List<GpuTexture> _assetTextures = [];

    private readonly HashSet<TextureFileFormat> _decompressedFormats = [];

    internal bool IsDecompressingTextures { get; set; }

    internal GpuUploads Uploads { get; }

    public GpuTextureFormatSupport SupportedTextureFormats
    {
        get
        {
            var formats = 0UL;
            foreach (var format in CompressedFormats)
            {
                var other = format switch
                {
                    TextureFileFormat.Bc7 => TextureFileFormat.Bc7Srgb,
                    TextureFileFormat.Bc7Srgb => TextureFileFormat.Bc7,
                    _ => format
                };
                if (IsDecompressingTextures || !IsTextureFileFormatSupported(format) || !IsTextureFileFormatSupported(other))
                {
                    formats |= GpuTextureFormatSupport.GetBit(format);
                }
            }

            return new GpuTextureFormatSupport(formats);
        }
    }

    public UploadJobBuilder UploadJob()
    {
        return Uploads.CreateBuilder();
    }

    public LoadJob<GpuTexture> LoadTextureAsJob(string name)
    {
        var application = Application.Current;
        var readJob = application.Jobs.Background.Schedule<ReadTextureJob, Result<CookedTexture>>(
            new ReadTextureJob(application.Assets, name, SupportedTextureFormats));
        var createJob = application.Jobs.MainThread.Schedule<CreateTextureJob, Result<Loaded<GpuTexture>>>(
            new CreateTextureJob(this, name, readJob), readJob);
        return new LoadJob<GpuTexture>(createJob);
    }

    public Result<GpuTexture> LoadTexture(string name)
    {
        return LoadTextureAsJob(name).TakeResult();
    }

    public Result<GpuTexture> CreateTexture(
        string name,
        CookedTexture cooked,
        bool? isSrgb = null)
    {
        var file = cooked.File;
        if (file.Format != cooked.CookedFormat && !IsTextureFileFormatSupported(cooked.CookedFormat) && _decompressedFormats.Add(cooked.CookedFormat))
        {
            LogTextureDecompressed((GpuTextureFormat)cooked.CookedFormat, (GpuTextureFormat)file.Format);
        }

        using var options = new GpuTextureOptions
        {
            Name = name,
            Type = GpuTextureType.TwoDimensional,
            Format = (GpuTextureFormat)GetFormat(file.Format, isSrgb),
            Usage = GpuTextureUsages.Sampler,
            Width = file.Width,
            Height = file.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = file.LevelCount
        };
        var texture = CreateTexture(options);
        if (texture.IsError)
        {
            LogTextureLoadFailed(name, texture.Error.Message);
        }

        return texture;
    }

    internal static Result<CookedTexture> ReadTexture(
        Assets assets,
        string name,
        GpuTextureFormatSupport formats)
    {
        var bytes = assets.ReadFile(name + TextureFile.Extension);
        return bytes.IsError ? bytes.Error : Assets.ReadCookedTexture(bytes.Value, formats);
    }

    internal Result<Loaded<GpuTexture>> CreateLoadedTexture(string name, JobHandle<Result<CookedTexture>> readJob)
    {
        var read = readJob.TakeResult();
        if (read.IsError)
        {
            return FailLoad(name, read.Error);
        }

        if (IsDisposed)
        {
            return FailLoad(name, new Error(ErrorCode.NotSupported, "Its GPU device was disposed."));
        }

        var texture = CreateTexture(name, read.Value);
        if (texture.IsError)
        {
            return texture.Error;
        }

        TrackAsset(texture.Value, name);
        return new Loaded<GpuTexture>(texture.Value, UploadJob().AddTexture(texture.Value, read.Value).Schedule());
    }

    internal void TrackAsset(GpuTexture texture, string name)
    {
        texture.AssetName = name;
        _assetTextures.Add(texture);
    }

    internal void UntrackAsset(GpuTexture texture)
    {
        _assetTextures.Remove(texture);
    }

    private static TextureFileFormat GetFormat(TextureFileFormat format, bool? isSrgb)
    {
        return (format, isSrgb) switch
        {
            (TextureFileFormat.Rgba8 or TextureFileFormat.Rgba8Srgb, true) => TextureFileFormat.Rgba8Srgb,
            (TextureFileFormat.Rgba8 or TextureFileFormat.Rgba8Srgb, false) => TextureFileFormat.Rgba8,
            (TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb, true) => TextureFileFormat.Bc7Srgb,
            (TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb, false) => TextureFileFormat.Bc7,
            _ => format
        };
    }

    private bool IsTextureFileFormatSupported(TextureFileFormat format)
    {
        return IsTextureFormatSupported((GpuTextureFormat)format, GpuTextureType.TwoDimensional, GpuTextureUsages.Sampler);
    }

    private Error FailLoad(string name, Error error)
    {
        LogTextureLoadFailed(name, error.Message);
        return error;
    }

    private void ReloadTextures(string name)
    {
        var textures = _assetTextures.Where(texture => texture.AssetName == name).ToList();
        if (textures.Count == 0)
        {
            return;
        }

        var read = ReadTexture(Application.Current.Assets, name, SupportedTextureFormats);
        if (read.IsError)
        {
            LogTextureLoadFailed(name, read.Error.Message);
            LogTextureReloadFailed(name);
            return;
        }

        foreach (var texture in textures)
        {
            if (!ReloadTexture(name, read.Value).TryGetValue(out var reloaded))
            {
                LogTextureReloadFailed(name);
                return;
            }

            using (reloaded)
            {
                texture.Exchange(reloaded);
            }
        }

        LogTextureReloaded(name);
    }

    private Result<GpuTexture> ReloadTexture(string name, CookedTexture cooked)
    {
        var texture = CreateTexture(name, cooked);
        if (texture.IsError)
        {
            return texture;
        }

        var uploaded = UploadJob().AddTexture(texture.Value, cooked).Schedule().Wait();
        if (!uploaded.IsError)
        {
            return texture;
        }

        texture.Value.Dispose();
        return uploaded.Error;
    }

    [LoggerMessage(LogEventId.TextureLoadFailed, LogLevel.Error, "Loading the texture {Name} failed: {Reason}")]
    private partial void LogTextureLoadFailed(string name, string reason);

    [LoggerMessage(LogEventId.TextureReloaded, LogLevel.Information, "Hot reload: reloaded the texture {Name}")]
    private partial void LogTextureReloaded(string name);

    [LoggerMessage(LogEventId.TextureReloadFailed, LogLevel.Error, "Hot reload: reloading the texture {Name} failed; the previous one stays in use")]
    private partial void LogTextureReloadFailed(string name);

    [LoggerMessage(
        LogEventId.TextureDecompressed,
        LogLevel.Information,
        "The GPU can't read {Format} textures, so they're decompressed to {DecompressedFormat}, which takes more of its memory")]
    private partial void LogTextureDecompressed(GpuTextureFormat format, GpuTextureFormat decompressedFormat);
}
