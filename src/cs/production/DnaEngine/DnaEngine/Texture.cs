// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents an image on the GPU, for a <see cref="Renderer2D" /> to draw.
/// </summary>
[PublicAPI]
public sealed unsafe class Texture : NativeHandleTyped<SDL_Texture>
{
    private readonly Renderer2D _renderer;
    private Palette? _palette;

    /// <summary>
    ///     Gets the width of the texture.
    /// </summary>
    public float Width { get; }

    /// <summary>
    ///     Gets the height of the texture.
    /// </summary>
    public float Height { get; }

    /// <summary>
    ///     Gets or sets the modulated color of the texture.
    /// </summary>
    public Rgb8U Color
    {
        get => GetColor();
        set => SetColor(value);
    }

    /// <summary>
    ///     Gets or sets the modulated color and alpha of the texture, where 1 doesn't change it. It's <see cref="Color" /> and
    ///     <see cref="Alpha" /> in one, and can have values above 1, such as for HDR.
    /// </summary>
    public Rgba32F ColorF
    {
        get => GetColorF();
        set => SetColorF(value);
    }

    /// <summary>
    ///     Gets or sets the modulated alpha of the texture.
    /// </summary>
    public byte Alpha
    {
        get => GetAlpha();
        set => SetAlpha(value);
    }

    /// <summary>
    ///     Gets or sets the blend mode of the texture.
    /// </summary>
    public BlendMode BlendMode
    {
        get => GetBlendMode();
        set => SetBlendMode(value);
    }

    /// <summary>
    ///     Gets or sets how the texture is drawn when it's larger or smaller than its own size. It's <see cref="ScaleMode.Linear" /> at first.
    /// </summary>
    public ScaleMode ScaleMode
    {
        get => GetScaleMode();
        set => SetScaleMode(value);
    }

    /// <summary>
    ///     Gets or sets the colors of a texture whose pixels are only numbers of colors, or <c>null</c> if it has none. It's not for other
    ///     pixel formats.
    /// </summary>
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

    /// <summary>
    ///     Replaces pixels of the texture. For pixels that change often, <see cref="Lock" /> is faster.
    /// </summary>
    /// <param name="pixels">The new pixels in the texture's format, row by row.</param>
    /// <param name="pitch">The number of bytes from one row in <paramref name="pixels" /> to the next one.</param>
    /// <param name="area">The area of the texture to replace. Use <c>null</c> for the entire texture.</param>
    /// <exception cref="ArgumentException"><paramref name="pixels" /> has too few rows for the area.</exception>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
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

    /// <summary>
    ///     Replaces all pixels of the texture with those of a surface.
    /// </summary>
    /// <param name="surface">The surface, with the size and pixel format of the texture. It can be any format, such as a camera's.</param>
    /// <exception cref="ArgumentException">The surface has another size or pixel format.</exception>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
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

    /// <summary>
    ///     Gets pixels of the texture to write, in memory that's fast to give to the GPU. Dispose the result to do that:
    ///     <code>
    ///         using (var pixels = texture.Lock())
    ///         {
    ///             pixels.Surface.Fill(Rgba8U.Black);
    ///         }
    ///     </code>
    /// </summary>
    /// <param name="area">The area of the texture to write. Use <c>null</c> for the entire texture.</param>
    /// <returns>The pixels. They can have any values, so write all of them.</returns>
    /// <exception cref="NativeFunctionFailedException">
    ///     Native function failed, such as when the texture isn't <see cref="TextureAccess.Streaming" />.
    /// </exception>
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
        // SDL frees the surface
        surface.Dispose();
        SDL_UnlockTexture(HandleTyped);
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // The renderer frees its textures too. The garbage collector isn't on the main thread, so it leaves that to the renderer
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
