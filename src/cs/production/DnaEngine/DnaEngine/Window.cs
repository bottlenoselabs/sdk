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

    internal Window(WindowOptions options)
    {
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

        HandleTyped = SDL_CreateWindow(
            options.TitleCString,
            options.Width,
            options.Height,
            flags);
        Handle = (IntPtr)HandleTyped;

        if (Handle == IntPtr.Zero)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateWindow), isExceptionThrown: true);
        }

        var windowId = (int)SDL_GetWindowID(HandleTyped).Data;
        if (windowId == 0)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetWindowID), isExceptionThrown: true);
        }

        _title = options.Title;
        Application.WindowsById[windowId] = this;
        Application.Current.OnWindowCreated((uint)windowId);

        if (options is { IsEnabledCreateSurface: true, IsEnabledCreateRenderer: true })
        {
            throw new InvalidOperationException(
                "Can not have window create surface and create renderer at the same time.");
        }

        if (options.IsEnabledCreateSurface)
        {
            var surfaceHandle = SDL_GetWindowSurface(HandleTyped);
            if (surfaceHandle == null)
            {
                Error.NativeFunctionFailed(nameof(SDL_GetWindowSurface), isExceptionThrown: true);
            }
            else
            {
                Surface = new Surface(surfaceHandle, isOwned: false);
            }
        }

        if (options.IsEnabledCreateRenderer)
        {
            var rendererHandle = SDL_CreateRenderer(HandleTyped, null);
            if (rendererHandle == null)
            {
                Error.NativeFunctionFailed(nameof(SDL_CreateRenderer), isExceptionThrown: true);
            }
            else
            {
                Renderer = new Renderer2D(rendererHandle);
            }
        }

        OnResize();
    }

    public bool TrySetPosition(int x, int y)
    {
        var isSuccess = SDL_SetWindowPosition(HandleTyped, x, y);
        return isSuccess;
    }

    public bool TryCenter()
    {
        return TrySetPosition(unchecked((int)SDL_WINDOWPOS_CENTERED), unchecked((int)SDL_WINDOWPOS_CENTERED));
    }

    public bool TrySetSize(int width, int height)
    {
        if (Checks.IsEnabled && (width <= 0 || height <= 0))
        {
            Checks.Fail($"Window.TrySetSize sets a size of at least 1 by 1, not {width} by {height}.");
            return false;
        }

        if (!SDL_SetWindowSize(HandleTyped, width, height))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetWindowSize));
            return false;
        }

        _ = SDL_SyncWindow(HandleTyped);
        OnResize();
        return true;
    }

    public bool TrySetFullscreen(bool isFullscreen)
    {
        if (!SDL_SetWindowFullscreen(HandleTyped, isFullscreen))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetWindowFullscreen));
            return false;
        }

        _ = SDL_SyncWindow(HandleTyped);
        OnResize();
        return true;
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

    public bool TrySetRelativeMouseMode(bool isRelative)
    {
        if (Application.Current is { IsHidden: false, IsReplayingInput: false } && !SDL_SetWindowRelativeMouseMode(HandleTyped, isRelative))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetWindowRelativeMouseMode));
            return false;
        }

        IsRelativeMouseMode = isRelative;
        return true;
    }

    public bool TryStartTextInput(Rectangle? cursorArea = null)
    {
        var area = cursorArea.GetValueOrDefault();
        if (!SDL_SetTextInputArea(HandleTyped, cursorArea == null ? null : (SDL_Rect*)&area, 0))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetTextInputArea));
        }

        if (!SDL_StartTextInput(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_StartTextInput));
            return false;
        }

        return true;
    }

    public void StopTextInput()
    {
        if (!SDL_StopTextInput(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_StopTextInput));
        }
    }

    public bool TryGetUsableDisplayBounds(out Rectangle bounds)
    {
        bounds = default;
        fixed (Rectangle* pointer = &bounds)
        {
            if (SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(HandleTyped), (SDL_Rect*)pointer))
            {
                return true;
            }
        }

        Error.NativeFunctionFailed(nameof(SDL_GetDisplayUsableBounds));
        return false;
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
