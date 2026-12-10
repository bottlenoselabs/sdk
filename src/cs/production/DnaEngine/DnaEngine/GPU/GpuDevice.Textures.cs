// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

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
        ArgumentNullException.ThrowIfNull(name);
        var application = Application.Current;
        var readJob = application.Jobs.Background.Schedule<ReadTextureJob, GpuTextureRead>(
            new ReadTextureJob(application.Assets, name, SupportedTextureFormats));
        var createJob = application.Jobs.MainThread.Schedule<CreateTextureJob, Loaded<GpuTexture>>(
            new CreateTextureJob(this, name, readJob), readJob);
        return new LoadJob<GpuTexture>(createJob);
    }

    public GpuTexture? LoadTexture(string name, out string? error)
    {
        return LoadTextureAsJob(name).TakeResult(out error);
    }

    public bool TryCreateTexture(
        string name,
        CookedTexture cooked,
        [NotNullWhen(true)] out GpuTexture? texture,
        bool? isSrgb = null)
    {
        ArgumentNullException.ThrowIfNull(cooked);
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
        if (TryCreateTexture(options, out texture))
        {
            return true;
        }

        LogTextureLoadFailed(name, "the GPU couldn't create it");
        return false;
    }

    internal static GpuTextureRead ReadTexture(
        Assets assets,
        string name,
        GpuTextureFormatSupport formats)
    {
        var bytes = assets.ReadFile(name + TextureFile.Extension, out var error);
        var texture = bytes == null ? null : Assets.ReadCookedTexture(bytes, formats, out error);
        return new GpuTextureRead(texture, error);
    }

    internal Loaded<GpuTexture> CreateLoadedTexture(string name, JobHandle<GpuTextureRead> readJob)
    {
        var read = readJob.TakeResult();
        if (read.Texture == null)
        {
            return FailLoad(name, read.Error ?? "it couldn't be read");
        }

        if (IsDisposed)
        {
            return FailLoad(name, "its GPU device was disposed");
        }

        GpuTexture? texture = null;
        try
        {
            if (!TryCreateTexture(name, read.Texture, out texture))
            {
                return new Loaded<GpuTexture>("the GPU couldn't create it");
            }

            TrackAsset(texture, name);
            var loaded = new Loaded<GpuTexture>(texture, UploadJob().AddTexture(texture, read.Texture).Schedule());
            texture = null;
            return loaded;
        }
        finally
        {
            ((IDisposable?)texture)?.Dispose();
        }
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

    private Loaded<GpuTexture> FailLoad(string name, string error)
    {
        LogTextureLoadFailed(name, error);
        return new Loaded<GpuTexture>(error);
    }

    private void ReloadTextures(string name)
    {
        var textures = _assetTextures.Where(texture => texture.AssetName == name).ToList();
        if (textures.Count == 0)
        {
            return;
        }

        var read = ReadTexture(Application.Current.Assets, name, SupportedTextureFormats);
        if (read.Texture == null)
        {
            LogTextureLoadFailed(name, read.Error ?? "it couldn't be read");
            LogTextureReloadFailed(name);
            return;
        }

        foreach (var texture in textures)
        {
            using var reloaded = ReloadTexture(name, read.Texture);
            if (reloaded == null)
            {
                LogTextureReloadFailed(name);
                return;
            }

            texture.Exchange(reloaded);
        }

        LogTextureReloaded(name);
    }

    private GpuTexture? ReloadTexture(string name, CookedTexture cooked)
    {
        GpuTexture? texture = null;
        try
        {
            if (!TryCreateTexture(name, cooked, out texture))
            {
                return null;
            }

            var uploadJob = UploadJob().AddTexture(texture, cooked).Schedule();
            uploadJob.Wait();
            if (uploadJob.Error != null)
            {
                return null;
            }

            var reloaded = texture;
            texture = null;
            return reloaded;
        }
        finally
        {
            ((IDisposable?)texture)?.Dispose();
        }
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
