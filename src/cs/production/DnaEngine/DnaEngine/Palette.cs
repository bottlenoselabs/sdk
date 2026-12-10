// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Palette : NativeHandleTyped<SDL_Palette>
{
    public int Count { get; }

    private Palette(SDL_Palette* handle, int count)
        : base(handle)
    {
        Count = count;
    }

    public static Result<Palette> Create(ReadOnlySpan<Rgba8U> colors)
    {
        if (colors.IsEmpty)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("Palette.Create takes at least one color, and there are none.");
            }

            return new Error(ErrorCode.OutOfRange, "A palette has at least one color.");
        }

        var handle = SDL_CreatePalette(colors.Length);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreatePalette));
        }

        var palette = new Palette(handle, colors.Length);
        palette.SetColors(colors);
        return palette;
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
}
