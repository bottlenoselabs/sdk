// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents a desktop operating system window using SDL.
/// </summary>
[PublicAPI]
public sealed unsafe class Window : NativeHandleTyped<SDL_Window>
{
    private string _title = string.Empty;

    private readonly ArenaNativeAllocator _allocator = new(1024);

    /// <summary>
    ///     Gets or sets the text title of the window.
    /// </summary>
    public string Title
    {
        get => _title;
        set => TrySetTitle(value);
    }

    /// <summary>
    ///     Gets the size of the window using the window's coordinate system.
    /// </summary>
    public Size Size { get; private set; }

    /// <summary>
    ///     Gets the size of the window in pixels for rendering.
    /// </summary>
    /// <remarks>
    ///     <see cref="SizeInPixels" /> may differ from <see cref="Size" /> if the window is on a high pixel density
    ///     display.
    /// </remarks>
    public Size SizeInPixels { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the window covers its whole display. See <see cref="TrySetFullscreen" />.
    /// </summary>
    /// <remarks>
    ///     The player can change it too, such as with the window's button on macOS.
    /// </remarks>
    public bool IsFullscreen => ((ulong)SDL_GetWindowFlags(HandleTyped) & SDL_WINDOW_FULLSCREEN) != 0;

    /// <summary>
    ///     Gets a value indicating whether the mouse is only for moving, such as to look around. See <see cref="TrySetRelativeMouseMode" />.
    /// </summary>
    public bool IsRelativeMouseMode { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether someone can enter text: see <see cref="TryStartTextInput" />.
    /// </summary>
    public bool IsTextInputActive => SDL_TextInputActive(HandleTyped);

    /// <summary>
    ///     Gets a value indicating whether the window is claimed by a <see cref="GpuDevice" />.
    /// </summary>
    public bool IsClaimed => Swapchain != null;

    /// <summary>
    ///     Gets the surface associated with the window.
    /// </summary>
    public Surface? Surface { get; internal set; }

    /// <summary>
    ///     Gets the renderer associated with the window.
    /// </summary>
    public Renderer2D? Renderer { get; internal set; }

    /// <summary>
    ///     Gets the swapchain instance associated with the window.
    /// </summary>
    public GpuSwapchain? Swapchain { get; internal set; }

    // Minimized, or completely covered by other windows. There's no need to draw it, and waiting for its next swapchain texture can take long.
    // Not every platform says that a minimized window is covered, and Windows says neither for one that's covered. A test draws every frame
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
                // SDL frees it with the window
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

    /// <summary>
    ///     Attempts to set the position of the window.
    /// </summary>
    /// <param name="x">The x coordinate of the window.</param>
    /// <param name="y">The y coordinate of the window.</param>
    /// <returns><c>true</c> if the window's position was successfully set; otherwise, <c>false</c>.</returns>
    public bool TrySetPosition(int x, int y)
    {
        var isSuccess = SDL_SetWindowPosition(HandleTyped, x, y);
        return isSuccess;
    }

    /// <summary>
    ///     Attempts to move the window to the center of its display.
    /// </summary>
    /// <returns><c>true</c> if the window's position was successfully set; otherwise, <c>false</c>.</returns>
    public bool TryCenter()
    {
        return TrySetPosition(unchecked((int)SDL_WINDOWPOS_CENTERED), unchecked((int)SDL_WINDOWPOS_CENTERED));
    }

    /// <summary>
    ///     Attempts to set the size of the window, and waits until it has changed.
    /// </summary>
    /// <param name="width">The width of the window, in the units of <see cref="Size" />.</param>
    /// <param name="height">The height of the window, in the units of <see cref="Size" />.</param>
    /// <returns>
    ///     <c>true</c> if the window's size was successfully set; otherwise, <c>false</c>. The operating system can choose another size, for
    ///     example when the display is smaller: see <see cref="Size" />.
    /// </returns>
    public bool TrySetSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!SDL_SetWindowSize(HandleTyped, width, height))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetWindowSize));
            return false;
        }

        // Some operating systems change it later. If that takes too long, there's an event for it
        _ = SDL_SyncWindow(HandleTyped);
        OnResize();
        return true;
    }

    /// <summary>
    ///     Attempts to make the window cover its whole display, or to go back to its size before that, and waits until it has changed.
    /// </summary>
    /// <param name="isFullscreen"><c>true</c> to cover the display; <c>false</c> to go back.</param>
    /// <returns>
    ///     <c>true</c> if the operating system took the request; otherwise, <c>false</c>. It can still decide otherwise: see
    ///     <see cref="IsFullscreen" />. A hidden window changes when it's shown.
    /// </returns>
    public bool TrySetFullscreen(bool isFullscreen)
    {
        if (!SDL_SetWindowFullscreen(HandleTyped, isFullscreen))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetWindowFullscreen));
            return false;
        }

        // As in TrySetSize
        _ = SDL_SyncWindow(HandleTyped);
        OnResize();
        return true;
    }

    /// <summary>
    ///     Gets where the mouse is at this moment, and not at the last <see cref="Application.OnMouseMove" />.
    /// </summary>
    /// <returns>
    ///     The position from the window's top left, in the units of <see cref="Size" />. It's outside of the window if the mouse is. Some
    ///     systems, such as Wayland, only know where the mouse is while it's in one of the application's windows. A replay of input has where it
    ///     was in the recording.
    /// </returns>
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

    /// <summary>
    ///     Moves the mouse.
    /// </summary>
    /// <param name="position">The position from the window's top left, in the units of <see cref="Size" />.</param>
    /// <remarks>
    ///     <para>
    ///         It does nothing if <see cref="Application.IsHidden" /> or <see cref="Application.IsReplayingInput" /> is <c>true</c>, because
    ///         the mouse is for other applications then, or of whoever watches the replay. A test has a mouse of its own, which moves.
    ///     </para>
    /// </remarks>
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

    /// <summary>
    ///     Attempts to make the mouse only for moving, such as to look around, or to make it a usual one again. While it is and the window has
    ///     the focus, it's hidden, it stays in the window, and it can move on without an end: use <see cref="MouseMoveEvent.PositionDelta" />.
    /// </summary>
    /// <param name="isRelative"><c>true</c> for a mouse that's only for moving; <c>false</c> for a usual one.</param>
    /// <returns><c>true</c> if the mode was set; otherwise, <c>false</c>, such as when the system doesn't have it.</returns>
    /// <remarks>
    ///     <para>
    ///         If <see cref="Application.IsHidden" /> or <see cref="Application.IsReplayingInput" /> is <c>true</c>, only
    ///         <see cref="IsRelativeMouseMode" /> changes, because the mouse is for other applications then, or of whoever watches the replay.
    ///         The mode is set when the replay ends.
    ///     </para>
    /// </remarks>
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

    /// <summary>
    ///     Attempts to let someone enter text in the window, such as a name: <see cref="Application.OnTextInput" /> is called with it, until
    ///     <see cref="StopTextInput" />. On a device without a keyboard, this usually shows one on the screen.
    /// </summary>
    /// <param name="cursorArea">
    ///     Where the text's cursor is, in the units of <see cref="Size" />. Systems show their suggestions next to it, such as for Japanese. Call
    ///     this again when it moves. If <c>null</c>, the system chooses a place.
    /// </param>
    /// <returns><c>true</c> if text can be entered; otherwise, <c>false</c>.</returns>
    public bool TryStartTextInput(Rectangle? cursorArea = null)
    {
        var area = cursorArea.GetValueOrDefault();
        if (!SDL_SetTextInputArea(HandleTyped, cursorArea == null ? null : (SDL_Rect*)&area, 0))
        {
            // It only matters for the suggestions
            Error.NativeFunctionFailed(nameof(SDL_SetTextInputArea));
        }

        if (!SDL_StartTextInput(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_StartTextInput));
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Ends what <see cref="TryStartTextInput" /> started. Do this when no text is entered anymore, because some systems keep keys for
    ///     themselves until then.
    /// </summary>
    public void StopTextInput()
    {
        if (!SDL_StopTextInput(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_StopTextInput));
        }
    }

    /// <summary>
    ///     Attempts to get the part of the window's display that windows can use, without the menu bar, the Dock or the taskbar.
    /// </summary>
    /// <param name="bounds">The position and the size, in the units of <see cref="Size" />.</param>
    /// <returns><c>true</c> if it's known; otherwise, <c>false</c>.</returns>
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

    /// <summary>
    ///     Presents the window's surface.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see cref="Present" /> should only be called on the main thread.
    ///     </para>
    /// </remarks>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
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

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        var windowId = (int)SDL_GetWindowID(HandleTyped).Data;
        if (windowId == 0)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetWindowID), isExceptionThrown: true);
        }

        Application.WindowsById.Remove(windowId);

        _allocator.Dispose();

        if (IsClaimed)
        {
            Swapchain!.Dispose();
            Swapchain = null;
        }

        // Before the window, which would free it too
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
            Error.NativeFunctionFailed(nameof(SDL_GetWindowSize), isExceptionThrown: true);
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
            Error.NativeFunctionFailed(nameof(SDL_GetWindowSizeInPixels), isExceptionThrown: true);
        }

        return new Size { Width = w, Height = h };
    }
}
