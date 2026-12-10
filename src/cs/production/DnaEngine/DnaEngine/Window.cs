// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Window : NativeHandleTyped<SDL_Window>
{
    private string _title = string.Empty;

    private readonly ArenaNativeAllocator _allocator = new(1024);

    public string Title
    {
        get => _title;
        set => TrySetTitle(value);
    }

    public Size Size { get; private set; }

    public Size SizeInPixels { get; private set; }

    public bool IsFullscreen => ((ulong)SDL_GetWindowFlags(HandleTyped) & SDL_WINDOW_FULLSCREEN) != 0;

    public bool IsRelativeMouseMode { get; private set; }

    public bool IsTextInputActive => SDL_TextInputActive(HandleTyped);

    public bool IsClaimed => Swapchain != null;

    public Surface? Surface { get; internal set; }

    public Renderer2D? Renderer { get; internal set; }

    public GpuSwapchain? Swapchain { get; internal set; }

    internal bool IsOccluded => Application.Current.TestSession == null &&
                                ((ulong)SDL_GetWindowFlags(HandleTyped) & (SDL_WINDOW_OCCLUDED | SDL_WINDOW_MINIMIZED)) != 0;

    private Window(SDL_Window* handle, string title)
    {
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        _title = title;
    }

    public Result SetPosition(int x, int y)
    {
        return SDL_SetWindowPosition(HandleTyped, x, y) ? Result.Success : Error.NativeFunctionFailed(nameof(SDL_SetWindowPosition));
    }

    public Result Center()
    {
        return SetPosition(unchecked((int)SDL_WINDOWPOS_CENTERED), unchecked((int)SDL_WINDOWPOS_CENTERED));
    }

    internal static Result<Window> Create(WindowOptions options)
    {
        if (options is { IsEnabledCreateSurface: true, IsEnabledCreateRenderer: true })
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("Application.CreateWindow creates a window with a surface or with a 2D renderer, not with both.");
            }

            return new Error(ErrorCode.NotSupported, "A window can't have both a surface and a 2D renderer.");
        }

        var flags = default(SDL_WindowFlags);

        if (options.IsResizable)
        {
            flags |= SDL_WINDOW_RESIZABLE;
        }

        if (options.IsStartingMaximized)
        {
            flags |= SDL_WINDOW_MAXIMIZED;
        }

        if (options.IsStartingHidden || Application.Current.IsHidden)
        {
            flags |= SDL_WINDOW_HIDDEN;
        }

        if (options.IsBorderless)
        {
            flags |= SDL_WINDOW_BORDERLESS;
        }

        if (options.IsAlwaysOnTop)
        {
            flags |= SDL_WINDOW_ALWAYS_ON_TOP;
        }

        if (options.IsUtility)
        {
            flags |= SDL_WINDOW_UTILITY;
        }

        if (options.IsEnabledHighPixelDensity)
        {
            flags |= SDL_WINDOW_HIGH_PIXEL_DENSITY;
        }

        var handle = SDL_CreateWindow(
            options.TitleCString,
            options.Width,
            options.Height,
            flags);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateWindow));
        }

        var windowId = (int)SDL_GetWindowID(handle).Data;
        if (windowId == 0)
        {
            var error = Error.NativeFunctionFailed(nameof(SDL_GetWindowID));
            SDL_DestroyWindow(handle);
            return error;
        }

        var window = new Window(handle, options.Title);
        Application.WindowsById[windowId] = window;
        Application.Current.OnWindowCreated((uint)windowId);
        if (options.IsEnabledCreateSurface)
        {
            var surfaceHandle = SDL_GetWindowSurface(handle);
            if (surfaceHandle == null)
            {
                var error = Error.NativeFunctionFailed(nameof(SDL_GetWindowSurface));
                window.Dispose();
                return error;
            }

            window.Surface = new Surface(surfaceHandle, isOwned: false);
        }

        if (options.IsEnabledCreateRenderer)
        {
            var rendererHandle = SDL_CreateRenderer(handle, null);
            if (rendererHandle == null)
            {
                var error = Error.NativeFunctionFailed(nameof(SDL_CreateRenderer));
                window.Dispose();
                return error;
            }

            window.Renderer = new Renderer2D(rendererHandle);
        }

        window.OnResize();
        return window;
    }

    public Result SetSize(int width, int height)
    {
        if (Checks.IsEnabled && (width <= 0 || height <= 0))
        {
            Checks.Fail($"Window.SetSize sets a size of at least 1 by 1, not {width} by {height}.");
            return new Error(ErrorCode.OutOfRange, $"A window is at least 1 by 1, not {width} by {height}.");
        }

        if (!SDL_SetWindowSize(HandleTyped, width, height))
        {
            return Error.NativeFunctionFailed(nameof(SDL_SetWindowSize));
        }

        _ = SDL_SyncWindow(HandleTyped);
        OnResize();
        return Result.Success;
    }

    public Result SetFullscreen(bool isFullscreen)
    {
        if (!SDL_SetWindowFullscreen(HandleTyped, isFullscreen))
        {
            return Error.NativeFunctionFailed(nameof(SDL_SetWindowFullscreen));
        }

        _ = SDL_SyncWindow(HandleTyped);
        OnResize();
        return Result.Success;
    }

    public Vector2 GetMousePosition()
    {
        var application = Application.Current;
        if (application.InputReplay is { } replay)
        {
            return replay.TakeMousePosition();
        }

        var position = GetMousePositionNow();
        application.InputRecorder?.RecordMousePosition(position);
        return position;
    }

    public void MoveMouse(Vector2 position)
    {
        if (Application.Current.TestSession is { } testSession)
        {
            testSession.MoveMouse(this, position);
        }
        else if (Application.Current is { IsHidden: false, IsReplayingInput: false })
        {
            SDL_WarpMouseInWindow(HandleTyped, position.X, position.Y);
        }
    }

    public Result SetRelativeMouseMode(bool isRelative)
    {
        if (Application.Current is { IsHidden: false, IsReplayingInput: false } && !SDL_SetWindowRelativeMouseMode(HandleTyped, isRelative))
        {
            return Error.NativeFunctionFailed(nameof(SDL_SetWindowRelativeMouseMode));
        }

        IsRelativeMouseMode = isRelative;
        return Result.Success;
    }

    public Result StartTextInput(Rectangle? cursorArea = null)
    {
        var area = cursorArea.GetValueOrDefault();
        if (!SDL_SetTextInputArea(HandleTyped, cursorArea == null ? null : (SDL_Rect*)&area, 0))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextInputArea));
        }

        return SDL_StartTextInput(HandleTyped) ? Result.Success : Error.NativeFunctionFailed(nameof(SDL_StartTextInput));
    }

    public void StopTextInput()
    {
        if (!SDL_StopTextInput(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_StopTextInput));
        }
    }

    public Result<Rectangle> GetUsableDisplayBounds()
    {
        Rectangle bounds;
        return SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(HandleTyped), (SDL_Rect*)&bounds)
            ? bounds
            : Error.NativeFunctionFailed(nameof(SDL_GetDisplayUsableBounds));
    }

    public void Present()
    {
        var isSuccess = SDL_UpdateWindowSurface(HandleTyped);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_UpdateWindowSurface));
        }
    }

    private Vector2 GetMousePositionNow()
    {
        if (Application.Current.TestSession is { } testSession)
        {
            return testSession.MousePosition;
        }

        Vector2 position;
        _ = SDL_GetGlobalMouseState(&position.X, &position.Y);
        int x;
        int y;
        if (!SDL_GetWindowPosition(HandleTyped, &x, &y))
        {
            Error.NativeFunctionFailed(nameof(SDL_GetWindowPosition));
        }

        return position - new Vector2(x, y);
    }

    internal void OnResize()
    {
        Size = GetSize();
        SizeInPixels = GetSizeInPixels();
        if (Application.Current.TestSession != null)
        {
            Renderer?.OnTestWindowResized();
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        var windowId = (int)SDL_GetWindowID(HandleTyped).Data;
        if (windowId == 0)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetWindowID));
        }

        Application.WindowsById.Remove(windowId);

        _allocator.Dispose();

        if (IsClaimed)
        {
            Swapchain!.Dispose();
            Swapchain = null;
        }

        Renderer?.Dispose();
        SDL_DestroyWindow(HandleTyped);
        base.Dispose(isDisposing);
    }

    private void TrySetTitle(string value)
    {
        _allocator.Reset();
        var cString = _allocator.AllocateCString(value);
        var isSuccess = SDL_SetWindowTitle(HandleTyped, cString);
        _allocator.Reset();

        if (isSuccess)
        {
            _title = value;
        }
        else
        {
            Error.NativeFunctionFailed(nameof(SDL_SetWindowTitle));
        }
    }

    private Size GetSize()
    {
        int w;
        int h;
        var isSuccess = SDL_GetWindowSize(HandleTyped, &w, &h);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetWindowSize));
        }

        return new Size { Width = w, Height = h };
    }

    private Size GetSizeInPixels()
    {
        int w;
        int h;
        var isSuccess = SDL_GetWindowSizeInPixels(HandleTyped, &w, &h);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetWindowSizeInPixels));
        }

        return new Size { Width = w, Height = h };
    }
}
