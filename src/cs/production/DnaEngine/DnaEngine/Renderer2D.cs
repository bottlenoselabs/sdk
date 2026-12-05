// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices.Marshalling;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents a context for rendering 2D graphics.
/// </summary>
[PublicAPI]
public sealed unsafe class Renderer2D : NativeHandleTyped<SDL_Renderer>
{
    /// <summary>
    ///     The width and height of each character of <see cref="RenderDebugText" />.
    /// </summary>
    public const int DebugTextCharacterSize = 8;

    /// <summary>
    ///     Gets or sets the color used for rendering operations such as <see cref="RenderRectangle" />,
    ///     <see cref="RenderLine" />, and <see cref="Clear" />.
    /// </summary>
    public Rgba8U DrawColor
    {
        get => GetDrawColor();
        set => SetDrawColor(value);
    }

    /// <summary>
    ///     Gets or sets <see cref="DrawColor" /> with more precision, where 1 is the most that a usual screen shows. It can have values above 1
    ///     for HDR.
    /// </summary>
    public Rgba32F DrawColorF
    {
        get => GetDrawColorF();
        set => SetDrawColorF(value);
    }

    /// <summary>
    ///     Gets or sets how see-through colors are mixed with what's already there, for everything but textures, which have their own. At first
    ///     it's <see cref="BlendMode.None" />.
    /// </summary>
    public BlendMode DrawBlendMode
    {
        get => GetDrawBlendMode();
        set => SetDrawBlendMode(value);
    }

    /// <summary>
    ///     Gets or sets the texture that everything is drawn into, or <c>null</c> for the window. It needs <see cref="TextureAccess.Target" />.
    ///     Set it to <c>null</c> before <see cref="Present" />.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A texture has its own <see cref="Viewport" />, <see cref="ClipRectangle" />, <see cref="Scale" /> and logical size.
    ///     </para>
    /// </remarks>
    public Texture? RenderTarget
    {
        // SDL draws into the window again when the texture is disposed
        get => _renderTarget is { IsDisposed: true } ? null : _renderTarget;
        set => SetRenderTarget(value);
    }

    /// <summary>
    ///     Gets or sets the part of the render target that everything is drawn into, and where the position (0, 0) is. It doesn't scale anything.
    ///     To draw into the entire render target again, use <see cref="ResetViewport" />.
    /// </summary>
    public Rectangle Viewport
    {
        get => GetViewport();
        set => SetViewport(value);
    }

    /// <summary>
    ///     Gets or sets the only part of the viewport that changes when something is drawn, or <c>null</c> for all of it. <see cref="Clear" />
    ///     ignores it.
    /// </summary>
    public Rectangle? ClipRectangle
    {
        get => GetClipRectangle();
        set => SetClipRectangle(value);
    }

    /// <summary>
    ///     Gets or sets what positions and sizes are multiplied with. It's (1, 1) if nothing is scaled.
    /// </summary>
    public Vector2 Scale
    {
        get => GetScale();
        set => SetScale(value);
    }

    /// <summary>
    ///     Gets the name of what draws, such as <c>metal</c>, <c>direct3d11</c>, or <c>software</c> for the CPU.
    /// </summary>
    public string Name => CString.ToString(SDL_GetRendererName(HandleTyped));

    /// <summary>
    ///     Gets the current <see cref="bottlenoselabs.DnaEngine.VSyncMode" />.
    /// </summary>
    public VSyncMode VSyncMode => GetVSyncMode();

    // Whether a test can take a screenshot
    internal bool HasTestFrame { get; private set; }

    private Texture? _renderTarget;

    internal Renderer2D(SDL_Renderer* handle)
        : base(handle)
    {
    }

    /// <summary>
    ///     Create a <see cref="Texture" /> from a <see cref="Surface" />.
    /// </summary>
    /// <param name="surface">The surface.</param>
    /// <returns>A new <see cref="Texture" /> instance.</returns>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    /// <remarks>
    ///     <para>
    ///         The surface is not modified or freed by <see cref="CreateTextureFrom" />.
    ///     </para>
    ///     <para>
    ///         <see cref="CreateTextureFrom" /> should only be called from the main thread.
    ///     </para>
    /// </remarks>
    public Texture CreateTextureFrom(Surface surface)
    {
        var textureHandle = SDL_CreateTextureFromSurface(
            (SDL_Renderer*)Handle, (SDL_Surface*)surface.Handle);
        if (textureHandle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateTextureFromSurface), true);
        }

        var texture = new Texture(this, textureHandle);
        return texture;
    }

    /// <summary>
    ///     Creates a <see cref="Texture" />. Its pixels can have any values until they're written.
    /// </summary>
    /// <param name="width">The width of the texture in pixels.</param>
    /// <param name="height">The height of the texture in pixels.</param>
    /// <param name="access">How the pixels of the texture change.</param>
    /// <param name="pixelFormat">The pixel format of the texture.</param>
    /// <returns>A new <see cref="Texture" /> instance.</returns>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public Texture CreateTexture(
        int width,
        int height,
        TextureAccess access = TextureAccess.Static,
        PixelFormat pixelFormat = PixelFormat.Rgba8888)
    {
        var texture = SDL_CreateTexture(HandleTyped, (SDL_PixelFormat)pixelFormat, (SDL_TextureAccess)access, width, height);
        if (texture == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateTexture), isExceptionThrown: true);
        }

        return new Texture(this, texture);
    }

    /// <summary>
    ///     Sets a size for everything that's drawn, which the renderer fits into the window. The game can draw as if the window always had this
    ///     size then.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="presentation">How it fits into the window.</param>
    /// <remarks>
    ///     <para>The positions of mouse events are still in the window's own size. Change them with <see cref="GetPositionFromWindow" />.</para>
    /// </remarks>
    public void SetLogicalSize(
        int width,
        int height,
        LogicalPresentation presentation = LogicalPresentation.Letterbox)
    {
        if (!SDL_SetRenderLogicalPresentation(HandleTyped, width, height, (SDL_RendererLogicalPresentation)presentation))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderLogicalPresentation), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Gets where a position in the window, such as the mouse's, is for the renderer. It's another one with a logical size, a
    ///     <see cref="Viewport" /> or a <see cref="Scale" />.
    /// </summary>
    /// <param name="windowPosition">The position in the window.</param>
    /// <returns>The position to draw at.</returns>
    public Vector2 GetPositionFromWindow(Vector2 windowPosition)
    {
        Vector2 position;
        if (!SDL_RenderCoordinatesFromWindow(HandleTyped, windowPosition.X, windowPosition.Y, &position.X, &position.Y))
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderCoordinatesFromWindow), isExceptionThrown: true);
        }

        return position;
    }

    /// <summary>
    ///     Draws into the entire render target again, after <see cref="Viewport" /> was set.
    /// </summary>
    public void ResetViewport()
    {
        if (!SDL_SetRenderViewport(HandleTyped, null))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderViewport), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Gets a copy of the pixels that are drawn so far. It's slow, because it waits for the GPU.
    /// </summary>
    /// <param name="area">The area in pixels, also with a logical size or a <see cref="Scale" />. Use <c>null</c> for the entire viewport.</param>
    /// <returns>A new <see cref="Surface" /> instance.</returns>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    /// <remarks>
    ///     <para>Call it before <see cref="Present" />: after it, there's nothing to read.</para>
    /// </remarks>
    public Surface ReadPixels(Rectangle? area = null)
    {
        var rectangle = area.GetValueOrDefault();
        var surface = SDL_RenderReadPixels(HandleTyped, area == null ? null : (SDL_Rect*)&rectangle);
        if (surface == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderReadPixels), isExceptionThrown: true);
        }

        return new Surface(surface);
    }

    /// <summary>
    ///     Clears the current entire rendering target with the <see cref="DrawColor" /> ignoring the viewport and the
    ///     clip rectangle.
    /// </summary>
    public void Clear()
    {
        SDL_RenderClear(HandleTyped);
    }

    /// <summary>
    ///     Updates the screen with any rendering performed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Call <see cref="Present" /> once a frame to present the back buffer to the screen. Rendering is
    ///         always performed on the back buffer first.
    ///     </para>
    ///     <para>
    ///         The back buffer should be considered invalidated after calling <see cref="Present" />. It is strongly
    ///         encouraged to call <see cref="Clear" /> to initialize the back buffer before any rendering operations
    ///         even if you plan to overwrite every pixel.
    ///     </para>
    ///     <para>
    ///         When rendering to a <see cref="Texture" />, there is no need to call <see cref="Present" /> and it
    ///         should not be called because textures don't have a back buffer. Calling <see cref="Present" /> is for
    ///         only updating the screen.
    ///     </para>
    /// </remarks>
    public void Present()
    {
        if (Application.Current.TestSession != null)
        {
            // Presenting waits for the screen, and then the frame can't be read back for a screenshot. Reading a pixel makes the renderer
            // finish the frame too
            TestScreenshot.FinishFrame(HandleTyped);
            HasTestFrame = true;
            return;
        }

        var isSuccess = SDL_RenderPresent(HandleTyped);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderPresent), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders a <see cref="Texture" /> to the current rendering target.
    /// </summary>
    /// <param name="texture">The texture to render.</param>
    /// <param name="sourceRectangle">
    ///     The rectangle area of the texture to render. Use <c>null</c> for the entire
    ///     texture.
    /// </param>
    /// <param name="destinationRectangle">
    ///     The rectangle area of the render target to render the texture to. Use <c>null</c>
    ///     for the entire render target.
    /// </param>
    public void RenderTexture(
        Texture texture,
        RectangleF? sourceRectangle = null,
        RectangleF? destinationRectangle = null)
    {
        SDL_FRect* src = null;
        SDL_FRect* dest = null;

        if (sourceRectangle != null)
        {
            var rect = sourceRectangle.Value;
            var srcRect = default(SDL_FRect);
            srcRect.x = rect.X;
            srcRect.y = rect.Y;
            srcRect.w = rect.Width;
            srcRect.h = rect.Height;
            src = &srcRect;
        }

        if (destinationRectangle != null)
        {
            var rect = destinationRectangle.Value;
            var destRect = default(SDL_FRect);
            destRect.x = rect.X;
            destRect.y = rect.Y;
            destRect.w = rect.Width;
            destRect.h = rect.Height;
            dest = &destRect;
        }

        var isSuccess = SDL_RenderTexture(HandleTyped, texture.HandleTyped, src, dest);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderTexture), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders a <see cref="Texture" /> to the current rendering target.
    /// </summary>
    /// <param name="texture">The texture to render.</param>
    /// <param name="sourceRectangle">
    ///     The rectangle area of the texture to render. Use <c>null</c> for the entire
    ///     texture.
    /// </param>
    /// <param name="destinationRectangle">
    ///     The rectangle area of the render target to render the texture to. Use <c>null</c>
    ///     for the entire render target.
    /// </param>
    /// <param name="angle">
    ///     The rotation angle in degrees. Rotation is applied clockwise to <paramref name="destinationRectangle" />
    ///     around the point <paramref name="center" />.
    /// </param>
    /// <param name="center">
    ///     The point that rotation is applied to. Use <c>null</c> to rotate around the center point of
    ///     <paramref name="destinationRectangle" />.
    /// </param>
    /// <param name="flipMode">
    ///     The flip mode applied to the texture.
    /// </param>
    public void RenderTextureRotated(
        Texture texture,
        RectangleF? sourceRectangle = null,
        RectangleF? destinationRectangle = null,
        float angle = 0,
        Vector2? center = null,
        FlipMode flipMode = FlipMode.None)
    {
        SDL_FRect* src = null;
        SDL_FRect* dest = null;

        if (sourceRectangle != null)
        {
            var rect = sourceRectangle.Value;
            var srcRect = default(SDL_FRect);
            srcRect.x = rect.X;
            srcRect.y = rect.Y;
            srcRect.w = rect.Width;
            srcRect.h = rect.Height;
            src = &srcRect;
        }

        if (destinationRectangle != null)
        {
            var rect = destinationRectangle.Value;
            var destRect = default(SDL_FRect);
            destRect.x = rect.X;
            destRect.y = rect.Y;
            destRect.w = rect.Width;
            destRect.h = rect.Height;
            dest = &destRect;
        }

        SDL_FPoint* centerPointer = null;
        if (center != null)
        {
            var centerValue = center.Value;
            var center1 = default(SDL_FPoint);
            center1.x = centerValue.X;
            center1.y = centerValue.Y;
            centerPointer = &center1;
        }

        var flip = (SDL_FlipMode)flipMode;
        var isSuccess = SDL_RenderTextureRotated(
            HandleTyped, texture.HandleTyped, src, dest, angle, centerPointer, flip);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderTextureRotated), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders a <see cref="Texture" /> to the current rendering target, with three of its corners at any positions. It can be rotated,
    ///     scaled and slanted.
    /// </summary>
    /// <param name="texture">The texture to render.</param>
    /// <param name="topLeft">Where the texture's top left corner is.</param>
    /// <param name="topRight">Where the texture's top right corner is.</param>
    /// <param name="bottomLeft">Where the texture's bottom left corner is.</param>
    /// <param name="sourceRectangle">
    ///     The rectangle area of the texture to render. Use <c>null</c> for the entire
    ///     texture.
    /// </param>
    public void RenderTextureAffine(
        Texture texture,
        Vector2 topLeft,
        Vector2 topRight,
        Vector2 bottomLeft,
        RectangleF? sourceRectangle = null)
    {
        var source = sourceRectangle.GetValueOrDefault();
        var isSuccess = SDL_RenderTextureAffine(
            HandleTyped,
            texture.HandleTyped,
            sourceRectangle == null ? null : (SDL_FRect*)&source,
            (SDL_FPoint*)&topLeft,
            (SDL_FPoint*)&topRight,
            (SDL_FPoint*)&bottomLeft);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderTextureAffine), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders triangles to the current render target.
    /// </summary>
    /// <param name="vertices">The corners of the triangles.</param>
    /// <param name="indices">
    ///     For each corner of each triangle, its place in <paramref name="vertices" />, so triangles can share corners. If it's empty, each three
    ///     vertices are a triangle.
    /// </param>
    /// <param name="texture">The texture on the triangles, or <c>null</c> for only their colors.</param>
    public void RenderGeometry(
        ReadOnlySpan<Vertex2D> vertices,
        ReadOnlySpan<int> indices = default,
        Texture? texture = null)
    {
        fixed (Vertex2D* verticesPointer = vertices)
        {
            fixed (int* indicesPointer = indices)
            {
                var isSuccess = SDL_RenderGeometry(
                    HandleTyped,
                    texture == null ? null : texture.HandleTyped,
                    (SDL_Vertex*)verticesPointer,
                    vertices.Length,
                    indicesPointer,
                    indices.Length);
                if (!isSuccess)
                {
                    Error.NativeFunctionFailed(nameof(SDL_RenderGeometry), isExceptionThrown: true);
                }
            }
        }
    }

    /// <summary>
    ///     Renders text to the current render target using the <see cref="DrawColor" />, with a small font that's always there. It's for
    ///     debugging: it only has ASCII characters, and each is a square of <see cref="DebugTextCharacterSize" />.
    /// </summary>
    /// <param name="text">The text. It's one line, and other characters are shown as a box or not at all.</param>
    /// <param name="x">The x coordinate of the text's left.</param>
    /// <param name="y">The y coordinate of the text's top.</param>
    public void RenderDebugText(
        string text,
        float x,
        float y)
    {
        scoped var utf8 = default(Utf8StringMarshaller.ManagedToUnmanagedIn);
        utf8.FromManaged(text, stackalloc byte[Utf8StringMarshaller.ManagedToUnmanagedIn.BufferSize]);
        var isSuccess = SDL_RenderDebugText(HandleTyped, x, y, utf8.ToUnmanaged());
        utf8.Free();
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderDebugText), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders filled rectangles to the current render target using the <see cref="DrawColor" />. It's faster than one at a time.
    /// </summary>
    /// <param name="rectangles">The rectangle areas.</param>
    public void RenderRectanglesFill(ReadOnlySpan<RectangleF> rectangles)
    {
        fixed (RectangleF* pointer = rectangles)
        {
            if (!SDL_RenderFillRects(HandleTyped, (SDL_FRect*)pointer, rectangles.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_RenderFillRects), isExceptionThrown: true);
            }
        }
    }

    /// <summary>
    ///     Renders outlined rectangles to the current render target using the <see cref="DrawColor" />. It's faster than one at a time.
    /// </summary>
    /// <param name="rectangles">The rectangle areas.</param>
    public void RenderRectangles(ReadOnlySpan<RectangleF> rectangles)
    {
        fixed (RectangleF* pointer = rectangles)
        {
            if (!SDL_RenderRects(HandleTyped, (SDL_FRect*)pointer, rectangles.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_RenderRects), isExceptionThrown: true);
            }
        }
    }

    /// <summary>
    ///     Renders connected lines to the current render target using the <see cref="DrawColor" />: from the first point to the second one, from
    ///     there to the third one, and so on.
    /// </summary>
    /// <param name="points">The points.</param>
    public void RenderLines(ReadOnlySpan<Vector2> points)
    {
        fixed (Vector2* pointer = points)
        {
            if (!SDL_RenderLines(HandleTyped, (SDL_FPoint*)pointer, points.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_RenderLines), isExceptionThrown: true);
            }
        }
    }

    /// <summary>
    ///     Renders points to the current render target using the <see cref="DrawColor" />. It's faster than one at a time.
    /// </summary>
    /// <param name="points">The points.</param>
    public void RenderPoints(ReadOnlySpan<Vector2> points)
    {
        fixed (Vector2* pointer = points)
        {
            if (!SDL_RenderPoints(HandleTyped, (SDL_FPoint*)pointer, points.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_RenderPoints), isExceptionThrown: true);
            }
        }
    }

    /// <summary>
    ///     Renders a filled rectangle to the current render target using the <see cref="DrawColor" />.
    /// </summary>
    /// <param name="rectangle">The rectangle area. Use <c>null</c> for the entire render target.</param>
    public void RenderRectangleFill(RectangleF? rectangle = null)
    {
        SDL_FRect* rect = null;

        if (rectangle != null)
        {
            var rectangle1 = rectangle.Value;
            var rect1 = default(SDL_FRect);
            rect1.x = rectangle1.X;
            rect1.y = rectangle1.Y;
            rect1.w = rectangle1.Width;
            rect1.h = rectangle1.Height;
            rect = &rect1;
        }

        var isSuccess = SDL_RenderFillRect(HandleTyped, rect);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderFillRect), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders an outlined rectangle to the current render target using the <see cref="DrawColor" />.
    /// </summary>
    /// <param name="rectangle">The rectangle area. Use <c>null</c> for the entire render target.</param>
    public void RenderRectangle(RectangleF? rectangle = null)
    {
        SDL_FRect* rect = null;

        if (rectangle != null)
        {
            var rectangle1 = rectangle.Value;
            var rect1 = default(SDL_FRect);
            rect1.x = rectangle1.X;
            rect1.y = rectangle1.Y;
            rect1.w = rectangle1.Width;
            rect1.h = rectangle1.Height;
            rect = &rect1;
        }

        var isSuccess = SDL_RenderRect(HandleTyped, rect);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderRect), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders a line to the current render target using the <see cref="DrawColor" />.
    /// </summary>
    /// <param name="x1">The x coordinate of the start point.</param>
    /// <param name="y1">The y coordinate of the start point.</param>
    /// <param name="x2">The x coordinate of the end point.</param>
    /// <param name="y2">The y coordinate of the end point.</param>
    public void RenderLine(
        float x1,
        float y1,
        float x2,
        float y2)
    {
        var isSuccess = SDL_RenderLine(HandleTyped, x1, y1, x2, y2);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderLine), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Renders a point to the current render target using the <see cref="DrawColor" />.
    /// </summary>
    /// <param name="x">The x coordinate of the point.</param>
    /// <param name="y">The y coordinate of the point.</param>
    public void RenderPoint(float x, float y)
    {
        var isSuccess = SDL_RenderPoint(HandleTyped, x, y);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderPoint), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Attempts to set the current <see cref="bottlenoselabs.DnaEngine.VSyncMode" />.
    /// </summary>
    /// <param name="value">The vertical sync mode.</param>
    /// <returns>
    ///     <c>true</c> if the vertical sync mode was successfully set; otherwise, <c>false</c> indicating
    ///     <paramref name="value" /> is not supported for the current driver.
    /// </returns>
    /// <remarks>
    ///     <para>Can return <c>false</c> if the <paramref name="value" /> is not supported by the current driver.</para>
    /// </remarks>
    public bool TrySetVSyncMode(VSyncMode value)
    {
        return SetVSyncMode(value);
    }

    // What's been drawn has the window's old size until it's presented
    internal void OnTestWindowResized()
    {
        _ = SDL_RenderPresent(HandleTyped);
        HasTestFrame = false;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        SDL_DestroyRenderer(HandleTyped);
        base.Dispose(isDisposing);
    }

    private Rgba8U GetDrawColor()
    {
        byte r;
        byte g;
        byte b;
        byte a;

        var isSuccess = SDL_GetRenderDrawColor(HandleTyped, &r, &g, &b, &a);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetRenderDrawColor), isExceptionThrown: true);
        }

        var color = new Rgba8U(r, g, b, a);
        return color;
    }

    private void SetDrawColor(in Rgba8U color)
    {
        var isSuccess = SDL_SetRenderDrawColor(HandleTyped, color.R, color.G, color.B, color.A);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderDrawColor), isExceptionThrown: true);
        }
    }

    private Rgba32F GetDrawColorF()
    {
        Rgba32F color;
        if (!SDL_GetRenderDrawColorFloat(HandleTyped, &color.R, &color.G, &color.B, &color.A))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetRenderDrawColorFloat), isExceptionThrown: true);
        }

        return color;
    }

    private void SetDrawColorF(in Rgba32F color)
    {
        if (!SDL_SetRenderDrawColorFloat(HandleTyped, color.R, color.G, color.B, color.A))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderDrawColorFloat), isExceptionThrown: true);
        }
    }

    private Rectangle? GetClipRectangle()
    {
        if (!SDL_RenderClipEnabled(HandleTyped))
        {
            return null;
        }

        Rectangle rectangle;
        if (!SDL_GetRenderClipRect(HandleTyped, (SDL_Rect*)&rectangle))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetRenderClipRect), isExceptionThrown: true);
        }

        return rectangle;
    }

    private void SetClipRectangle(Rectangle? value)
    {
        var rectangle = value.GetValueOrDefault();
        if (!SDL_SetRenderClipRect(HandleTyped, value == null ? null : (SDL_Rect*)&rectangle))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderClipRect), isExceptionThrown: true);
        }
    }

    private Vector2 GetScale()
    {
        Vector2 scale;
        if (!SDL_GetRenderScale(HandleTyped, &scale.X, &scale.Y))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetRenderScale), isExceptionThrown: true);
        }

        return scale;
    }

    private void SetScale(Vector2 scale)
    {
        if (!SDL_SetRenderScale(HandleTyped, scale.X, scale.Y))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderScale), isExceptionThrown: true);
        }
    }

    private BlendMode GetDrawBlendMode()
    {
        BlendMode blendMode;
        if (!SDL_GetRenderDrawBlendMode(HandleTyped, (SDL_BlendMode*)&blendMode))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetRenderDrawBlendMode), isExceptionThrown: true);
        }

        return blendMode;
    }

    private void SetDrawBlendMode(BlendMode blendMode)
    {
        if (!SDL_SetRenderDrawBlendMode(HandleTyped, (uint)blendMode))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderDrawBlendMode), isExceptionThrown: true);
        }
    }

    private void SetRenderTarget(Texture? texture)
    {
        if (!SDL_SetRenderTarget(HandleTyped, texture == null ? null : texture.HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderTarget), isExceptionThrown: true);
        }

        _renderTarget = texture;
    }

    private Rectangle GetViewport()
    {
        SDL_Rect rect;
        var isSuccess = SDL_GetRenderViewport(HandleTyped, &rect);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetRenderViewport), isExceptionThrown: true);
        }

        var viewport = *(Rectangle*)&rect;
        return viewport;
    }

    private void SetViewport(in Rectangle rectangle)
    {
        fixed (Rectangle* rectanglePointer = &rectangle)
        {
            var pointer = (SDL_Rect*)rectanglePointer;
            var isSuccess = SDL_SetRenderViewport(HandleTyped, pointer);
            if (!isSuccess)
            {
                Error.NativeFunctionFailed(nameof(SDL_SetRenderViewport), isExceptionThrown: true);
            }
        }
    }

    private VSyncMode GetVSyncMode()
    {
        int vsync;
        var isSuccess = SDL_GetRenderVSync(HandleTyped, &vsync);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetRenderVSync));
            return VSyncMode.Unknown;
        }

        return vsync switch
        {
            0 => VSyncMode.Disabled,
            1 => VSyncMode.EnabledEveryRefresh,
            2 => VSyncMode.EnabledEverySecondRefresh,
            -1 => VSyncMode.Adaptive,
            _ => VSyncMode.Unknown
        };
    }

    private bool SetVSyncMode(VSyncMode value)
    {
        if (value == VSyncMode.Unknown)
        {
            return false;
        }

        var vsync = value switch
        {
            VSyncMode.Disabled => 0,
            VSyncMode.EnabledEveryRefresh => 1,
            VSyncMode.EnabledEverySecondRefresh => 2,
            VSyncMode.Adaptive => -1,
            _ => 0
        };

        var isSuccess = SDL_SetRenderVSync(HandleTyped, vsync);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderVSync));
        }

        return isSuccess;
    }
}
