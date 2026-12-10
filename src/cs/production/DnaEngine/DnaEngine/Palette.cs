// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Palette : NativeHandleTyped<SDL_Palette>
{
    public int Count { get; }

    public Palette(ReadOnlySpan<Rgba8U> colors)
        : base(Create(colors.Length))
    {
        Count = colors.Length;
        SetColors(colors);
    }

    public void SetColors(ReadOnlySpan<Rgba8U> colors, int firstIndex = 0)
    {
        if (Checks.IsEnabled && (firstIndex < 0 || firstIndex > Count - colors.Length))
        {
            Checks.Fail($"Palette.SetColors sets colors from 0 to {Count}, not {colors.Length} from {firstIndex}.");
            return;
        }

        fixed (SDL_Color* pointer = MemoryMarshal.Cast<Rgba8U, SDL_Color>(colors))
        {
            if (!SDL_SetPaletteColors(HandleTyped, pointer, firstIndex, colors.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetPaletteColors));
            }
        }
    }

    protected override void Dispose(bool isDisposing)
    {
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
