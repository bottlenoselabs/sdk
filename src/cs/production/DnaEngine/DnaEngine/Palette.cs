// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents the colors of a <see cref="Texture" /> whose pixels are only numbers of colors, such as with
///     <see cref="PixelFormat.Index8" />. Several textures can use the same one.
/// </summary>
[PublicAPI]
public sealed unsafe class Palette : NativeHandleTyped<SDL_Palette>
{
    /// <summary>
    ///     Gets the number of colors.
    /// </summary>
    public int Count { get; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Palette" /> class.
    /// </summary>
    /// <param name="colors">The colors. For <see cref="PixelFormat.Index8" /> there can be up to 256.</param>
    /// <exception cref="ArgumentException">There are no colors.</exception>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public Palette(ReadOnlySpan<Rgba8U> colors)
        : base(Create(colors.Length))
    {
        Count = colors.Length;
        SetColors(colors);
    }

    /// <summary>
    ///     Replaces colors. The textures that use the palette are drawn with the new ones from then on.
    /// </summary>
    /// <param name="colors">The colors.</param>
    /// <param name="firstIndex">The number of the first color to replace.</param>
    /// <exception cref="ArgumentOutOfRangeException">The palette doesn't have as many colors.</exception>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public void SetColors(ReadOnlySpan<Rgba8U> colors, int firstIndex = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstIndex, Count - colors.Length);
        // The same bytes as SDL's colors, without copying them
        fixed (SDL_Color* pointer = MemoryMarshal.Cast<Rgba8U, SDL_Color>(colors))
        {
            if (!SDL_SetPaletteColors(HandleTyped, pointer, firstIndex, colors.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetPaletteColors), isExceptionThrown: true);
            }
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // Textures that still use it keep it in SDL. The garbage collector isn't on the main thread, and SDL's counter isn't for several
        if (isDisposing)
        {
            SDL_DestroyPalette(HandleTyped);
        }

        base.Dispose(isDisposing);
    }

    private static SDL_Palette* Create(int count)
    {
        if (count == 0)
        {
            throw new ArgumentException("There are no colors.", nameof(count));
        }

        var palette = SDL_CreatePalette(count);
        if (palette == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreatePalette), isExceptionThrown: true);
        }

        return palette;
    }
}
