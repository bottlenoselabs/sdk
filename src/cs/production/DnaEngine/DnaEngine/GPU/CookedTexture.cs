// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class CookedTexture
{
    internal CookedTexture(TextureFile file, TextureFileFormat cookedFormat)
    {
        File = file;
        CookedFormat = cookedFormat;
    }

    public int Width => File.Width;

    public int Height => File.Height;

    public int LevelCount => File.LevelCount;

    internal TextureFile File { get; }

    internal TextureFileFormat CookedFormat { get; }

    internal static CookedTexture Create(TextureFile file, GpuTextureFormatSupport formats)
    {
        if (!file.IsCompressed || !formats.IsDecompressed(file.Format))
        {
            return new CookedTexture(file, file.Format);
        }

        var format = TextureDecoder.GetDecompressedFormat(file.Format);
        var levels = new byte[TextureFile.GetLevelsLength(format, file.Width, file.Height, file.LevelCount)];
        var offset = 0;
        for (var level = 0; level < file.LevelCount; level++)
        {
            var (width, height) = file.GetLevelSize(level);
            var length = TextureFile.GetLevelLength(format, width, height);
            TextureDecoder.Decompress(file.Format, width, height, file.GetLevel(level).Span, levels.AsSpan(offset, length));
            offset += length;
        }

        return new CookedTexture(new TextureFile(format, file.Width, file.Height, file.LevelCount, levels), file.Format);
    }

    internal int GetLevelCost(int level)
    {
        var (width, height) = File.GetLevelSize(level);
        return TextureFile.GetLevelLength(CookedFormat, width, height);
    }
}
