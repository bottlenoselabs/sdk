// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

internal sealed unsafe class GpuFontResources : IDisposable
{
    private void* _fontMemory;

    private GpuFontResources(
        TTF_Font* font,
        void* fontMemory,
        GpuTexture atlas,
        Dictionary<int, GpuFontGlyph> glyphs,
        CookedCharacters characters,
        FontMeasures measures,
        float distanceRange,
        float size)
    {
        Font = font;
        _fontMemory = fontMemory;
        Atlas = atlas;
        Glyphs = glyphs;
        Characters = characters;
        Measures = measures;
        DistanceRange = distanceRange;
        Size = size;
    }

    public TTF_Font* Font { get; private set; }

    public IReadOnlyDictionary<int, GpuFontGlyph> Glyphs { get; }

    public CookedCharacters Characters { get; }

    public FontMeasures Measures { get; }

    public GpuTexture Atlas { get; }

    public float DistanceRange { get; }

    public float Size { get; }

    public static Result<GpuFontResources> Load(
        GpuDevice device,
        Assets assets,
        string path)
    {
        var bytesResult = assets.ReadFile(path);
        if (!bytesResult.TryGetValue(out var bytes))
        {
            return bytesResult.Error;
        }

        if (!FontFile.TryRead(bytes, out var file, out var damage))
        {
            return new Error(ErrorCode.FileDamaged, $"{path}: {damage}");
        }

        if (!TryInitialize())
        {
            return new Error(
                ErrorCode.NativeLibraryMissing,
                "The native SDL_ttf library isn't next to the game. It's in the bottlenoselabs.SDL.Ttf package, which bottlenoselabs.DnaEngine depends on.");
        }

        if (!TTF_Init())
        {
            return NativeFunctionFailed(nameof(TTF_Init));
        }

        var fontMemory = NativeMemory.Alloc((nuint)file.Font.Length);
        file.Font.Span.CopyTo(new Span<byte>(fontMemory, file.Font.Length));
        var font = TTF_OpenFontIO(SDL_IOFromMem(fontMemory, (ulong)file.Font.Length), true, TextLayout.Size);
        if (font == null)
        {
            var error = NativeFunctionFailed(nameof(TTF_OpenFontIO));
            NativeMemory.Free(fontMemory);
            TTF_Quit();
            return error;
        }

        TextLayout.SetUp(font);
        var glyphs = ReadGlyphs(font, file);
        var atlasResult = CreateAtlas(device, file);
        if (!atlasResult.TryGetValue(out var atlas))
        {
            TTF_CloseFont(font);
            NativeMemory.Free(fontMemory);
            TTF_Quit();
            return atlasResult.Error;
        }

        var measures = FontMeasures.Read(font, file.CapHeight, file.XHeight);
        return new GpuFontResources(font, fontMemory, atlas, glyphs, new CookedCharacters([.. file.Characters]), measures, file.DistanceRange, file.Size);
    }

    internal static Error NativeFunctionFailed(string functionName)
    {
        return new Error(ErrorCode.NativeFunctionFailed, $"{functionName} failed: {CString.ToString(SDL_GetError())}");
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

    private static Result<GpuTexture> CreateAtlas(GpuDevice device, FontFile file)
    {
        var transferBufferResult = device.CreateUploadTransferBuffer(file.AtlasPixels.Length);
        if (!transferBufferResult.TryGetValue(out var transferBuffer))
        {
            return transferBufferResult.Error;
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
            var atlasResult = device.CreateTexture(options);
            if (!atlasResult.TryGetValue(out var atlas))
            {
                return atlasResult.Error;
            }

            var commandBufferResult = device.GetCommandBuffer();
            if (!commandBufferResult.TryGetValue(out var commandBuffer))
            {
                atlas.Dispose();
                return commandBufferResult.Error;
            }

            file.AtlasPixels.Span.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToTexture(transferBuffer, 0, atlas, file.AtlasWidth, file.AtlasHeight);
                copyPass.End();
            }

            commandBuffer.Submit();
            return atlas;
        }
    }
}
