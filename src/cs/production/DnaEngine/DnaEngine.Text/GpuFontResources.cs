// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

internal sealed unsafe partial class GpuFontResources : IDisposable
{
    private void* _fontMemory;

    private GpuFontResources(
        TTF_Font* font,
        void* fontMemory,
        GpuTexture atlas,
        Dictionary<int, GpuFontGlyph> glyphs,
        float distanceRange,
        float size)
    {
        Font = font;
        _fontMemory = fontMemory;
        Atlas = atlas;
        Glyphs = glyphs;
        DistanceRange = distanceRange;
        Size = size;
    }

    public TTF_Font* Font { get; private set; }

    public IReadOnlyDictionary<int, GpuFontGlyph> Glyphs { get; }

    public GpuTexture Atlas { get; }

    public float DistanceRange { get; }

    public float Size { get; }

    public static bool TryLoad(
        GpuDevice device,
        Assets assets,
        ILogger logger,
        string path,
        [NotNullWhen(true)] out GpuFontResources? resources)
    {
        resources = null;
        FontFile file;
        try
        {
            file = FontFile.Read(File.ReadAllBytes(assets.GetFullPath(path)));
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

        if (!TryInitialize())
        {
            LogLoadFailed(logger, path, "The native SDL_ttf library isn't next to the game. It's in the bottlenoselabs.SDL.Ttf package, which bottlenoselabs.DnaEngine depends on.");
            return false;
        }

        if (!TTF_Init())
        {
            LogLoadFailed(logger, path, CString.ToString(SDL_GetError()));
            return false;
        }

        var fontMemory = NativeMemory.Alloc((nuint)file.Font.Length);
        file.Font.Span.CopyTo(new Span<byte>(fontMemory, file.Font.Length));
        var font = TTF_OpenFontIO(SDL_IOFromMem(fontMemory, (ulong)file.Font.Length), true, TextLayout.Size);
        if (font == null)
        {
            LogLoadFailed(logger, path, CString.ToString(SDL_GetError()));
            NativeMemory.Free(fontMemory);
            TTF_Quit();
            return false;
        }

        TextLayout.SetUp(font);
        var glyphs = ReadGlyphs(font, file);
        var atlas = CreateAtlas(device, file);
        if (atlas == null)
        {
            LogLoadFailed(logger, path, "Creating the atlas's texture failed.");
            TTF_CloseFont(font);
            NativeMemory.Free(fontMemory);
            TTF_Quit();
            return false;
        }

        resources = new GpuFontResources(font, fontMemory, atlas, glyphs, file.DistanceRange, file.Size);
        return true;
    }

    public void Dispose()
    {
        if (Font == null)
        {
            return;
        }

        TTF_CloseFont(Font);
        Font = null;
        NativeMemory.Free(_fontMemory);
        _fontMemory = null;
        TTF_Quit();
        Atlas.Dispose();
    }

    private static Dictionary<int, GpuFontGlyph> ReadGlyphs(TTF_Font* font, FontFile file)
    {
        var atlasSize = new Vector2(file.AtlasWidth, file.AtlasHeight);
        var glyphs = new Dictionary<int, GpuFontGlyph>(file.Glyphs.Count);
        foreach (var glyph in file.Glyphs)
        {
            if (GpuFontGlyph.TryCreate(font, glyph, atlasSize, out var atlasGlyph))
            {
                glyphs[glyph.Index] = atlasGlyph;
            }
        }

        return glyphs;
    }

    private static GpuTexture? CreateAtlas(GpuDevice device, FontFile file)
    {
        if (!device.TryCreateUploadTransferBuffer(file.AtlasPixels.Length, out var transferBuffer))
        {
            return null;
        }

        using var options = new GpuTextureOptions
        {
            Name = "Font atlas",
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.Sampler,
            Width = file.AtlasWidth,
            Height = file.AtlasHeight,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        using (transferBuffer)
        {
            if (!device.TryCreateTexture(options, out var atlas))
            {
                return null;
            }

            file.AtlasPixels.Span.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            var commandBuffer = device.GetCommandBuffer();
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToTexture(transferBuffer, 0, atlas, file.AtlasWidth, file.AtlasHeight);
                copyPass.End();
            }

            commandBuffer.Submit();
            return atlas;
        }
    }

    [LoggerMessage(LogEventId.FontLoadFailed, LogLevel.Error, "Loading the font {Path} failed: {Reason}")]
    private static partial void LogLoadFailed(
        ILogger logger,
        string path,
        string reason);
}
