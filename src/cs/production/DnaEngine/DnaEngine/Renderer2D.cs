// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices.Marshalling;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Renderer2D : NativeHandleTyped<SDL_Renderer>
{
    public const int DebugTextCharacterSize = 8;

    public Rgba8U DrawColor
    {
        get => GetDrawColor();
        set => SetDrawColor(value);
    }

    public Rgba32F DrawColorF
    {
        get => GetDrawColorF();
        set => SetDrawColorF(value);
    }

    public BlendMode DrawBlendMode
    {
        get => GetDrawBlendMode();
        set => SetDrawBlendMode(value);
    }

    public Texture? RenderTarget
    {
        get => _renderTarget is { IsDisposed: true } ? null : _renderTarget;
        set => SetRenderTarget(value);
    }

    public Rectangle Viewport
    {
        get => GetViewport();
        set => SetViewport(value);
    }

    public Rectangle? ClipRectangle
    {
        get => GetClipRectangle();
        set => SetClipRectangle(value);
    }

    public Vector2 Scale
    {
        get => GetScale();
        set => SetScale(value);
    }

    public string Name => CString.ToString(SDL_GetRendererName(HandleTyped));

    public VSyncMode VSyncMode => GetVSyncMode();

    internal bool HasTestFrame { get; private set; }

    private Texture? _renderTarget;

    internal Renderer2D(SDL_Renderer* handle)
        : base(handle)
    {
    }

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

    public Vector2 GetPositionFromWindow(Vector2 windowPosition)
    {
        Vector2 position;
        if (!SDL_RenderCoordinatesFromWindow(HandleTyped, windowPosition.X, windowPosition.Y, &position.X, &position.Y))
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderCoordinatesFromWindow), isExceptionThrown: true);
        }

        return position;
    }

    public void ResetViewport()
    {
        if (!SDL_SetRenderViewport(HandleTyped, null))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetRenderViewport), isExceptionThrown: true);
        }
    }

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

    public void Clear()
    {
        SDL_RenderClear(HandleTyped);
    }

    public void Present()
    {
        if (Application.Current.TestSession != null)
        {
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

    public void RenderPoint(float x, float y)
    {
        var isSuccess = SDL_RenderPoint(HandleTyped, x, y);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_RenderPoint), isExceptionThrown: true);
        }
    }

    public bool TrySetVSyncMode(VSyncMode value)
    {
        return SetVSyncMode(value);
    }

    internal void OnTestWindowResized()
    {
        _ = SDL_RenderPresent(HandleTyped);
        HasTestFrame = false;
    }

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
