// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Texture : NativeHandleTyped<SDL_Texture>
{
    private readonly Renderer2D _renderer;
    private Palette? _palette;

    public float Width { get; }

    public float Height { get; }

    public Rgb8U Color
    {
        get => GetColor();
        set => SetColor(value);
    }

    public Rgba32F ColorF
    {
        get => GetColorF();
        set => SetColorF(value);
    }

    public byte Alpha
    {
        get => GetAlpha();
        set => SetAlpha(value);
    }

    public BlendMode BlendMode
    {
        get => GetBlendMode();
        set => SetBlendMode(value);
    }

    public ScaleMode ScaleMode
    {
        get => GetScaleMode();
        set => SetScaleMode(value);
    }

    public Palette? Palette
    {
        get => _palette;
        set => SetPalette(value);
    }

    internal Texture(Renderer2D renderer, SDL_Texture* handle)
        : base(handle)
    {
        _renderer = renderer;
        float width;
        float height;
        var isSuccess = SDL_GetTextureSize(HandleTyped, &width, &height);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetTextureSize));
        }

        Width = width;
        Height = height;
    }

    public void Update(
        ReadOnlySpan<byte> pixels,
        int pitch,
        Rectangle? area = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pitch);
        var rectangle = area ?? new Rectangle(0, 0, (int)Width, (int)Height);
        var format = SDL_GetPixelFormatDetails(HandleTyped->format);
        if (format == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetPixelFormatDetails), isExceptionThrown: true);
        }

        var rowSize = (long)rectangle.Width * format->bytes_per_pixel;
        if (pitch < rowSize || pixels.Length < ((long)pitch * (rectangle.Height - 1)) + rowSize)
        {
            throw new ArgumentException("There are fewer pixels than the area has.", nameof(pixels));
        }

        fixed (byte* pixelsPointer = pixels)
        {
            if (!SDL_UpdateTexture(HandleTyped, (SDL_Rect*)&rectangle, pixelsPointer, pitch))
            {
                Error.NativeFunctionFailed(nameof(SDL_UpdateTexture), isExceptionThrown: true);
            }
        }
    }

    public void Update(Surface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (surface.Width != (int)Width || surface.Height != (int)Height || (SDL_PixelFormat)surface.PixelFormat != HandleTyped->format)
        {
            throw new ArgumentException("The surface has another size or pixel format than the texture.", nameof(surface));
        }

        if (!SDL_UpdateTexture(HandleTyped, null, (void*)surface.DataPointer, surface.Pitch))
        {
            Error.NativeFunctionFailed(nameof(SDL_UpdateTexture), isExceptionThrown: true);
        }
    }

    public TextureLock Lock(Rectangle? area = null)
    {
        var rectangle = area.GetValueOrDefault();
        SDL_Surface* surface;
        if (!SDL_LockTextureToSurface(HandleTyped, area == null ? null : (SDL_Rect*)&rectangle, &surface))
        {
            Error.NativeFunctionFailed(nameof(SDL_LockTextureToSurface), isExceptionThrown: true);
        }

        return new TextureLock(this, new Surface(surface, isOwned: false));
    }

    internal void Unlock(Surface surface)
    {
        surface.Dispose();
        SDL_UnlockTexture(HandleTyped);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing && !_renderer.IsDisposed)
        {
            SDL_DestroyTexture(HandleTyped);
        }

        base.Dispose(isDisposing);
    }

    private Rgba32F GetColorF()
    {
        Rgba32F color;
        if (!SDL_GetTextureColorModFloat(HandleTyped, &color.R, &color.G, &color.B))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetTextureColorModFloat), isExceptionThrown: true);
        }

        if (!SDL_GetTextureAlphaModFloat(HandleTyped, &color.A))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetTextureAlphaModFloat), isExceptionThrown: true);
        }

        return color;
    }

    private void SetColorF(in Rgba32F color)
    {
        if (!SDL_SetTextureColorModFloat(HandleTyped, color.R, color.G, color.B))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextureColorModFloat), isExceptionThrown: true);
        }

        if (!SDL_SetTextureAlphaModFloat(HandleTyped, color.A))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextureAlphaModFloat), isExceptionThrown: true);
        }
    }

    private Rgb8U GetColor()
    {
        byte r;
        byte g;
        byte b;

        var isSuccess = SDL_GetTextureColorMod(HandleTyped, &r, &g, &b);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetTextureColorMod), isExceptionThrown: true);
        }

        var color = new Rgb8U(r, g, b);
        return color;
    }

    private void SetColor(in Rgb8U color)
    {
        var isSuccess = SDL_SetTextureColorMod(HandleTyped, color.R, color.G, color.B);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextureColorMod), isExceptionThrown: true);
        }
    }

    private byte GetAlpha()
    {
        byte a;

        var isSuccess = SDL_GetTextureAlphaMod(HandleTyped, &a);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetTextureAlphaMod), isExceptionThrown: true);
        }

        return a;
    }

    private void SetAlpha(in byte value)
    {
        var isSuccess = SDL_SetTextureAlphaMod(HandleTyped, value);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextureAlphaMod), isExceptionThrown: true);
        }
    }

    private BlendMode GetBlendMode()
    {
        BlendMode blendMode;

        var pointer = (SDL_BlendMode*)&blendMode;
        var isSuccess = SDL_GetTextureBlendMode(HandleTyped, pointer);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetTextureBlendMode), isExceptionThrown: true);
        }

        return blendMode;
    }

    private void SetBlendMode(BlendMode blendMode)
    {
        var pointer = (SDL_BlendMode*)&blendMode;
        var isSuccess = SDL_SetTextureBlendMode(HandleTyped, *pointer);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextureBlendMode), isExceptionThrown: true);
        }
    }

    private ScaleMode GetScaleMode()
    {
        ScaleMode scaleMode;
        if (!SDL_GetTextureScaleMode(HandleTyped, (SDL_ScaleMode*)&scaleMode))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetTextureScaleMode), isExceptionThrown: true);
        }

        return scaleMode;
    }

    private void SetScaleMode(ScaleMode scaleMode)
    {
        if (!SDL_SetTextureScaleMode(HandleTyped, (SDL_ScaleMode)scaleMode))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextureScaleMode), isExceptionThrown: true);
        }
    }

    private void SetPalette(Palette? palette)
    {
        if (!SDL_SetTexturePalette(HandleTyped, palette == null ? null : palette.HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTexturePalette), isExceptionThrown: true);
        }

        _palette = palette;
    }
}
