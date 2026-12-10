// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct UploadJobBuilder
{
    private readonly GpuUploads? _uploads;
    private readonly GpuUploadList? _list;
    private readonly int _version;

    internal UploadJobBuilder(GpuUploads uploads, GpuUploadList list)
    {
        _uploads = uploads;
        _list = list;
        _version = list.Version;
    }

    public UploadJobBuilder AddBuffer(
        GpuDataBuffer buffer,
        ReadOnlyMemory<byte> data,
        int offset = 0)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (CheckBuilding(nameof(AddBuffer)) && !data.IsEmpty)
        {
            _list.Items.Add(GpuUpload.ToBuffer(buffer, offset, data));
        }

        return this;
    }

    public UploadJobBuilder AddTexture(
        GpuTexture texture,
        ReadOnlyMemory<byte> pixels,
        int level = 0,
        bool isGeneratingMipmaps = false)
    {
        ArgumentNullException.ThrowIfNull(texture);
        if (!CheckBuilding(nameof(AddTexture)) || !CheckPixels(texture, pixels, level))
        {
            return this;
        }

        var size = GetLevelSize(texture, level);
        _list.Items.Add(GpuUpload.ToTexture(texture, level, size, pixels, pixels.Length));
        if (isGeneratingMipmaps)
        {
            _list.Items.Add(GpuUpload.ToMipmaps(texture));
        }

        return this;
    }

    public UploadJobBuilder AddTexture(GpuTexture texture, CookedTexture cooked)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(cooked);
        if (!CheckBuilding(nameof(AddTexture)))
        {
            return this;
        }

        var file = cooked.File;
        for (var level = 0; level < file.LevelCount; level++)
        {
            _list.Items.Add(GpuUpload.ToTexture(texture, level, file.GetLevelSize(level), file.GetLevel(level), cooked.GetLevelCost(level)));
        }

        return this;
    }

    public UploadJob Schedule()
    {
        return CheckBuilding(nameof(Schedule)) ? _uploads.Schedule(_list) : default;
    }

    private static (int Width, int Height) GetLevelSize(GpuTexture texture, int level)
    {
        return (Math.Max(texture.Width >> level, 1), Math.Max(texture.Height >> level, 1));
    }

    private static bool CheckPixels(
        GpuTexture texture,
        ReadOnlyMemory<byte> pixels,
        int level)
    {
        if (!Checks.IsEnabled)
        {
            return true;
        }

        var (width, height) = GetLevelSize(texture, level);
        var length = SDL_CalculateGPUTextureFormatSize((SDL_GPUTextureFormat)texture.Format, (uint)width, (uint)height, 1);
        if (level >= 0 && level < texture.MipMapLevelsCount && length == pixels.Length)
        {
            return true;
        }

        Checks.Fail(
            Checks.Logger,
            $"UploadJobBuilder.AddTexture uploads a level of the texture, from 0 to {texture.MipMapLevelsCount - 1}, with {length} bytes for {width} by {height} pixels of {texture.Format}, not level {level} with {pixels.Length} bytes.");
        return false;
    }

    [MemberNotNullWhen(true, nameof(_uploads), nameof(_list))]
    private bool CheckBuilding(string function)
    {
        if (_uploads != null && _list != null && _list.Version == _version)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(
                Checks.Logger,
                _list == null
                    ? $"UploadJobBuilder.{function} is for a builder that GpuDevice.UploadJob gave, not a default UploadJobBuilder."
                    : $"UploadJobBuilder.{function} is for a builder that isn't scheduled yet, and this one was scheduled already.");
        }

        return false;
    }
}
