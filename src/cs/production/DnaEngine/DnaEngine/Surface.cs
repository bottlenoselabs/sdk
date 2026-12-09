// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Surface : NativeHandleTyped<SDL_Surface>
{
    private readonly bool _isOwned;

    public int Width => HandleTyped == null ? 0 : HandleTyped->w;

    public int Height => HandleTyped == null ? 0 : HandleTyped->h;

    public PixelFormat PixelFormat => HandleTyped == null ? 0 : (PixelFormat)HandleTyped->format;

    public IntPtr DataPointer => HandleTyped == null ? IntPtr.Zero : (IntPtr)HandleTyped->pixels;

    public int Pitch => HandleTyped == null ? 0 : HandleTyped->pitch;

    public Span<byte> Pixels => HandleTyped == null ? default : new Span<byte>(HandleTyped->pixels, HandleTyped->pitch * HandleTyped->h);

    public Rgb8U ColorKey
    {
        get => GetColorKey();
        set => SetColorKey(value);
    }

    public Rectangle ClipRectangle
    {
        get
        {
            GetClipRectangle(out var rect);
            return rect;
        }
        set => SetClipRectangle(value);
    }

    internal Surface(SDL_Surface* handle, bool isOwned = true)
        : base(handle)
    {
        _isOwned = isOwned;
    }

    public Surface ConvertTo(PixelFormat pixelFormat)
    {
        var surface = SDL_ConvertSurface(HandleTyped, (SDL_PixelFormat)pixelFormat);
        if (surface == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_ConvertSurface), isExceptionThrown: true);
        }

        return new Surface(surface);
    }

    public uint MapRgb(Rgb8U color)
    {
        var mappedColor = SDL_MapSurfaceRGB(HandleTyped, color.R, color.G, color.B);
        return mappedColor;
    }

    public void BlitTo(Surface destinationSurface, ScaleMode? scaleMode = null)
    {
        var src = HandleTyped;
        var dst = destinationSurface.HandleTyped;
        var srcRect = (SDL_Rect*)null;
        var dstRect = (SDL_Rect*)null;

        if (scaleMode == null)
        {
            var isSuccess = SDL_BlitSurface(src, srcRect, dst, dstRect);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_BlitSurface));
            }
        }
        else
        {
            var isSuccess = SDL_BlitSurfaceScaled(
                src, srcRect, dst, dstRect, (SDL_ScaleMode)scaleMode.Value);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_BlitSurfaceScaled));
            }
        }
    }

    public bool BlitTo(
        Surface destinationSurface,
        ref Rectangle sourceRectangle,
        ref Rectangle destinationRectangle,
        ScaleMode? scaleMode = null)
    {
        var src = HandleTyped;
        var dst = destinationSurface.HandleTyped;
        var srcRect = (SDL_Rect*)Unsafe.AsPointer(ref sourceRectangle);
        var dstRect = (SDL_Rect*)Unsafe.AsPointer(ref destinationRectangle);

        bool isSuccess;
        if (scaleMode == null)
        {
            isSuccess = SDL_BlitSurface(src, srcRect, dst, dstRect);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_BlitSurface));
            }
        }
        else
        {
            isSuccess = SDL_BlitSurfaceScaled(
                src, srcRect, dst, dstRect, (SDL_ScaleMode)scaleMode.Value);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_BlitSurfaceScaled));
            }
        }

        if (isSuccess)
        {
            sourceRectangle = Unsafe.AsRef<Rectangle>(srcRect);
            destinationRectangle = Unsafe.AsRef<Rectangle>(dstRect);
        }

        return isSuccess;
    }

    public void Fill(uint pixelColor)
    {
        var isSuccess = SDL_FillSurfaceRect(HandleTyped, null, pixelColor);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_FillSurfaceRect), isExceptionThrown: true);
        }
    }

    public void Fill(Rgba8U color)
    {
        Fill(SDL_MapSurfaceRGBA(HandleTyped, color.R, color.G, color.B, color.A));
    }

    public void FillRectangle(in Rectangle rectangle, Rgba8U color)
    {
        FillRectangle(rectangle, SDL_MapSurfaceRGBA(HandleTyped, color.R, color.G, color.B, color.A));
    }

    public void FillRectangle(in Rectangle rectangle, uint pixelColor)
    {
        fixed (Rectangle* rectanglePointer = &rectangle)
        {
            var rectanglePointer2 = (SDL_Rect*)rectanglePointer;
            var isSuccess = SDL_FillSurfaceRect(HandleTyped, rectanglePointer2, pixelColor);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_FillSurfaceRect), isExceptionThrown: true);
            }
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (_isOwned)
        {
            SDL_DestroySurface(HandleTyped);
        }

        base.Dispose(isDisposing);
    }

    private void GetClipRectangle(out Rectangle rectangle)
    {
        fixed (Rectangle* rectanglePointer = &rectangle)
        {
            var rectanglePointer2 = (SDL_Rect*)rectanglePointer;
            var isSuccess = SDL_GetSurfaceClipRect(HandleTyped, rectanglePointer2);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_SetSurfaceClipRect), isExceptionThrown: true);
            }
        }
    }

    private void SetClipRectangle(in Rectangle rectangle)
    {
        fixed (Rectangle* rectanglePointer = &rectangle)
        {
            var rectanglePointer2 = (SDL_Rect*)rectanglePointer;
            var isSuccess = SDL_SetSurfaceClipRect(HandleTyped, rectanglePointer2);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_SetSurfaceClipRect), isExceptionThrown: true);
            }
        }
    }

    private Rgb8U GetColorKey()
    {
        var hasColorKey = SDL_SurfaceHasColorKey(HandleTyped);
        if (!hasColorKey)
        {
            return Rgb8U.Transparent;
        }

        uint colorKeyMapped;
        var isSuccess = SDL_GetSurfaceColorKey(HandleTyped, &colorKeyMapped);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetSurfaceColorKey), isExceptionThrown: true);
        }

        var pixelFormat = (SDL_PixelFormat)PixelFormat;
        var pixelFormatDetails = SDL_GetPixelFormatDetails(pixelFormat);
        if (pixelFormatDetails == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetPixelFormatDetails), isExceptionThrown: true);
        }

        byte r;
        byte g;
        byte b;
        SDL_GetRGB(colorKeyMapped, pixelFormatDetails, null, &r, &g, &b);

        var color = new Rgb8U(r, g, b);
        return color;
    }

    private void SetColorKey(Rgb8U value)
    {
        var colorKeyMapped = MapRgb(value);
        var isSuccess = SDL_SetSurfaceColorKey(HandleTyped, true, colorKeyMapped);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetSurfaceColorKey), isExceptionThrown: true);
        }
    }
}
