// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.ImGui;

namespace bottlenoselabs.DnaEngine.ImGui;

/// <summary>
///     Shows Dear ImGui over a game, for development tools. Make the tools with <see cref="Gui" />, between <see cref="BeginFrame" /> and
///     <see cref="Draw" />.
/// </summary>
/// <remarks>
///     <para>
///         Windows can be docked to each other, and on Windows, macOS and X11 also dragged out of the game's window, to anywhere on the
///         desktop.
///     </para>
///     <para>
///         Give it all events with <see cref="HandleEvent" />, from <see cref="Application.OnEvent" />. Each frame, call
///         <see cref="BeginFrame" />, then show the tools, and <see cref="Draw" /> after drawing the game.
///     </para>
///     <para>
///         ImGui keeps one current context for the whole process, so use it from one thread only, and create one overlay.
///     </para>
/// </remarks>
[PublicAPI]
public sealed unsafe partial class ImGuiOverlay : Disposable
{
    private readonly Window _window;
    private readonly ImGuiRenderer _renderer;
    private readonly ImGuiWindows _windows;
    private readonly ImGuiContext* _context;
    private readonly IntPtr _settingsPath;
    private readonly Dictionary<ImGuiMouseCursor, IntPtr> _cursors = [];
    private SDL_Cursor* _gameCursor;
    private ImGuiMouseCursor? _shownCursor;
    private bool _isFrameBegun;
    private uint _hoveredWindowId;
    private int _mouseLeaveFrame = int.MaxValue;

    private ImGuiOverlay(
        GpuDevice device,
        Window window,
        ImGuiRenderer renderer,
        string? settingsPath)
    {
        _window = window;
        _renderer = renderer;
        _context = ImGui_CreateContext(null);
        ImGui_SetCurrentContext(_context);

        var io = ImGui_GetIO();

        // ImGui loads the file in the first frame, and saves it a moment after something changed, and at the end. It keeps the pointer.
        // Without a path it saves nothing; its own default is in whatever folder the game is run from
        _settingsPath = settingsPath == null ? IntPtr.Zero : Marshal.StringToCoTaskMemUTF8(settingsPath);
        io->IniFilename = (byte*)_settingsPath;
        io->IniSavingRate = 1; // Second. Its default of 5 loses more when the game crashes or is stopped
        io->ConfigFlags |= ImGuiConfigFlags.ImGuiConfigFlags_DockingEnable;
        io->BackendFlags |= ImGuiBackendFlags.ImGuiBackendFlags_HasMouseCursors |
                            ImGuiBackendFlags.ImGuiBackendFlags_RendererHasTextures |
                            ImGuiBackendFlags.ImGuiBackendFlags_RendererHasVtxOffset;

        // On Windows and Linux, a window on a display with a scale of 150% has more pixels, and ImGui has to be bigger. On macOS the
        // window's size doesn't have the scale in it, and this is 1
        var scale = SDL_GetWindowDisplayScale(window.HandleTyped) / SDL_GetWindowPixelDensity(window.HandleTyped);
        if (float.IsFinite(scale) && scale > 0)
        {
            var style = ImGui_GetStyle();
            ImGuiStyle_ScaleAllSizes(style, scale);
            style->FontScaleDpi = scale;
        }

        ImGuiPlatform.Connect();
        _windows = new ImGuiWindows(device, window);
    }

    /// <summary>
    ///     Gets a value indicating whether the mouse is over ImGui, or ImGui is being dragged. The game should ignore the mouse then.
    /// </summary>
    public bool IsMouseCaptured => ImGui_GetIO()->WantCaptureMouse;

    /// <summary>
    ///     Gets a value indicating whether ImGui is using the keyboard, such as for typing in a text box. The game should ignore the keyboard
    ///     then.
    /// </summary>
    public bool IsKeyboardCaptured => ImGui_GetIO()->WantCaptureKeyboard;

    /// <summary>
    ///     Attempts to create a new <see cref="ImGuiOverlay" /> instance.
    /// </summary>
    /// <param name="device">The GPU device, which has claimed <paramref name="window" />.</param>
    /// <param name="window">The game's window.</param>
    /// <param name="overlay">If successful, a new <see cref="ImGuiOverlay" /> instance; otherwise, <c>null</c>.</param>
    /// <param name="settingsPath">
    ///     The file to save the positions and sizes of ImGui's windows in, and how they're docked, for the next time the game runs. Its folder is
    ///     created if it doesn't exist. If <c>null</c>, they aren't saved.
    /// </param>
    /// <returns>
    ///     <c>true</c> if the overlay was created; otherwise, <c>false</c>, and the reason is logged, such as when the native ImGui library
    ///     isn't there.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="window" /> isn't claimed by a GPU device.</exception>
    public static bool TryCreate(
        GpuDevice device,
        Window window,
        [NotNullWhen(true)] out ImGuiOverlay? overlay,
        string? settingsPath = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(window);
        if (window.Swapchain == null)
        {
            throw new ArgumentException("A GPU device has to claim the window first.", nameof(window));
        }

        overlay = null;
        if (!bottlenoselabs.ImGui.Interop.TryInitialize())
        {
            LogNativeLibraryMissing(Application.Current.Logger);
            return false;
        }

#pragma warning disable CA2000 // The overlay disposes it
        if (!ImGuiRenderer.TryCreate(device, window.Swapchain.TextureFormat, out var renderer))
#pragma warning restore CA2000
        {
            return false;
        }

        overlay = new ImGuiOverlay(device, window, renderer, TryCreateSettingsFolder(settingsPath) ? settingsPath : null);
        return true;
    }

    /// <summary>
    ///     Gets one of the game's textures to show in this frame, with <see cref="Gui.Image" />. Get it again each frame.
    /// </summary>
    /// <param name="texture">
    ///     The texture. It needs <see cref="GpuTextureUsages.Sampler" />, and to be two-dimensional. One with an sRGB format is shown with the
    ///     colors it was made from.
    /// </param>
    /// <returns>What <see cref="Gui.Image" /> takes.</returns>
    /// <exception cref="ArgumentException"><paramref name="texture" /> can't be shown.</exception>
    public ImTextureRef GetTexture(GpuTexture texture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ObjectDisposedException.ThrowIf(texture.IsDisposed, texture);
        if ((texture.Usages & GpuTextureUsages.Sampler) == 0 || texture.Type != GpuTextureType.TwoDimensional)
        {
            throw new ArgumentException("Only a two-dimensional texture with GpuTextureUsages.Sampler can be shown.", nameof(texture));
        }

        return new ImTextureRef { _TexID = _renderer.AddGameTexture(texture) };
    }

    /// <summary>
    ///     Gives an event to ImGui, if it's for one of its windows or the game's. Call it for every event, from
    ///     <see cref="Application.OnEvent" />.
    /// </summary>
    /// <param name="e">The event.</param>
    public void HandleEvent(in SDL_Event e)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        var io = ImGui_GetIO();
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION when _windows.FindViewport(e.motion.windowID) != null:
                var position = _windows.GetPosition(e.motion.windowID, e.motion.x, e.motion.y);
                ImGuiIO_AddMousePosEvent(io, position.X, position.Y);
                break;

            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL when _windows.FindViewport(e.wheel.windowID) != null:
                ImGuiIO_AddMouseWheelEvent(io, -e.wheel.x, e.wheel.y);
                break;

            // Whatever window it's for: a button that's released after its window closed is released too
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN when _windows.FindViewport(e.button.windowID) != null:
                HandleMouseButton(io, e.button);
                break;

            case SDL_EventType.SDL_EVENT_KEY_UP:
            case SDL_EventType.SDL_EVENT_KEY_DOWN when _windows.FindViewport(e.key.windowID) != null:
                HandleKey(io, e.key);
                break;

            case SDL_EventType.SDL_EVENT_TEXT_INPUT when _windows.FindViewport(e.text.windowID) != null:
                ImGuiIO_AddInputCharactersUTF8(io, (byte*)(IntPtr)e.text.text);
                break;

            case >= SDL_EventType.SDL_EVENT_DISPLAY_FIRST and <= SDL_EventType.SDL_EVENT_DISPLAY_LAST:
                _windows.UpdateMonitors();
                break;

            case >= SDL_EventType.SDL_EVENT_WINDOW_FIRST and <= SDL_EventType.SDL_EVENT_WINDOW_LAST:
                HandleWindowEvent(io, e.window);
                break;
        }
    }

    /// <summary>
    ///     Begins a frame. The tools can be shown after this, until <see cref="Draw" />.
    /// </summary>
    /// <param name="deltaTime">The time since the previous frame.</param>
    public void BeginFrame(TimeSpan deltaTime)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        // The previous frame wasn't drawn
        if (_isFrameBegun)
        {
            EndFrame();
        }

        _renderer.ClearGameTextures();
        var io = ImGui_GetIO();
        io->DisplaySize = new Vector2(_window.Size.Width, _window.Size.Height);
        io->DisplayFramebufferScale = new Vector2(SDL_GetWindowPixelDensity(_window.HandleTyped));
        io->DeltaTime = Math.Max((float)deltaTime.TotalSeconds, 0.00001f); // ImGui doesn't accept 0
        UpdateMouse(io);
        UpdateCursor(io);
        ImGui_NewFrame();
        _isFrameBegun = true;
    }

    /// <summary>
    ///     Ends the frame, and draws it over what's already in a texture. Also draws the windows that are outside of the game's. Call it outside of
    ///     a render pass.
    /// </summary>
    /// <param name="commandBuffer">The command buffer. It has to be submitted.</param>
    /// <param name="target">
    ///     The texture to draw into, usually the game window's. It has to have the same format as the window's. If <c>null</c>, such as when the
    ///     game's window is minimized or covered, only the windows outside of it are drawn.
    /// </param>
    /// <exception cref="InvalidOperationException"><see cref="BeginFrame" /> wasn't called.</exception>
    public void Draw(GpuCommandBuffer commandBuffer, GpuTexture? target)
    {
        ArgumentNullException.ThrowIfNull(commandBuffer);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!_isFrameBegun)
        {
            throw new InvalidOperationException("Call BeginFrame before Draw.");
        }

        EndFrame();
        if (target != null)
        {
            _renderer.Draw(ImGui_GetDrawData(), commandBuffer, target, GpuRenderTargetLoadOperation.Load);
        }

        _windows.DrawOutsideWindows(_renderer, commandBuffer);
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        if (!isDisposing)
        {
            return;
        }

        ShowGameCursor();
        foreach (var cursor in _cursors.Values)
        {
            SDL_DestroyCursor((SDL_Cursor*)cursor);
        }

        if (_isFrameBegun)
        {
            EndFrame();
        }

        ImGuiPlatform.Disconnect();
        _windows.Dispose();

        // ImGui wants to know that its textures are gone before its context is
        var textures = ImGui_GetPlatformIO()->Textures;
        for (var i = 0; i < textures.Size; i++)
        {
            ImTextureData_SetTexID(textures.Data[i], 0);
            ImTextureData_SetStatus(textures.Data[i], ImTextureStatus.ImTextureStatus_Destroyed);
        }

        _renderer.Dispose();
        ImGui_DestroyContext(_context); // Saves the settings
        Marshal.FreeCoTaskMem(_settingsPath);
    }

    private static bool TryCreateSettingsFolder(string? settingsPath)
    {
        if (settingsPath == null)
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settingsPath))!);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogSettingsNotSaved(Application.Current.Logger, settingsPath, e.Message);
            return false;
        }
    }

    // Also opens, moves and closes the windows outside of the game's
    private void EndFrame()
    {
        _isFrameBegun = false;
        ImGui_Render();
        if (_windows.IsEnabled)
        {
            ImGui_UpdatePlatformWindows();
        }
    }

    private void HandleWindowEvent(ImGuiIO* io, in SDL_WindowEvent e)
    {
        var viewport = _windows.FindViewport(e.windowID);
        if (viewport == null)
        {
            return;
        }

        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_WINDOW_MOUSE_ENTER:
                _hoveredWindowId = e.windowID.Data;
                _mouseLeaveFrame = int.MaxValue;
                break;

            // Not at once: when a window is dragged out of the game's, the mouse leaves one just before it enters the other
            case SDL_EventType.SDL_EVENT_WINDOW_MOUSE_LEAVE:
                _mouseLeaveFrame = ImGui_GetFrameCount() + 1;
                break;

            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED:
                ImGuiIO_AddFocusEvent(io, true);
                break;

            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST:
                ImGuiIO_AddFocusEvent(io, false);
                break;

            case SDL_EventType.SDL_EVENT_WINDOW_MOVED:
                viewport->PlatformRequestMove = true;
                break;

            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED:
                viewport->PlatformRequestResize = true;
                break;

            case SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED when viewport != ImGui_GetMainViewport():
                viewport->PlatformRequestClose = true;
                break;

            case SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED when _windows.IsOnlyOtherWindowOutside():
                var quitEvent = default(SDL_Event);
                quitEvent.type = (uint)SDL_EventType.SDL_EVENT_QUIT;
                _ = SDL_PushEvent(&quitEvent);
                break;
        }
    }

    private void UpdateMouse(ImGuiIO* io)
    {
        if (ImGui_GetFrameCount() >= _mouseLeaveFrame && !ImGui_IsAnyMouseDown())
        {
            _mouseLeaveFrame = int.MaxValue;
            _hoveredWindowId = 0;
            ImGuiIO_AddMousePosEvent(io, -float.MaxValue, -float.MaxValue);
        }

        // Tells ImGui which window is under the mouse when they overlap. Otherwise it guesses, as it has to on macOS, where SDL doesn't know for
        // windows that aren't the active one, and while something is dragged, when SDL only knows where the drag began
        if (_windows.IsEnabled && !OperatingSystem.IsMacOS() && ImGui_GetDragDropPayload() == null)
        {
            io->BackendFlags |= ImGuiBackendFlags.ImGuiBackendFlags_HasMouseHoveredViewport;
            var viewport = _windows.FindViewport(_hoveredWindowId);
            ImGuiIO_AddMouseViewportEvent(io, viewport == null ? 0 : viewport->ID);
        }
        else
        {
            io->BackendFlags &= ~ImGuiBackendFlags.ImGuiBackendFlags_HasMouseHoveredViewport;
        }
    }

    private static void HandleMouseButton(ImGuiIO* io, in SDL_MouseButtonEvent e)
    {
        // SDL has the middle button second, and ImGui third
        var button = (int)e.button switch
        {
            1 => 0,
            2 => 2,
            3 => 1,
            4 => 3,
            5 => 4,
            _ => -1
        };
        if (button >= 0)
        {
            ImGuiIO_AddMouseButtonEvent(io, button, (bool)e.down);
        }
    }

    private static void HandleKey(ImGuiIO* io, in SDL_KeyboardEvent e)
    {
        var modifiers = (uint)e.mod;
        ImGuiIO_AddKeyEvent(io, ImGuiKey.ImGuiMod_Ctrl, (modifiers & SDL_KMOD_CTRL) != 0);
        ImGuiIO_AddKeyEvent(io, ImGuiKey.ImGuiMod_Shift, (modifiers & SDL_KMOD_SHIFT) != 0);
        ImGuiIO_AddKeyEvent(io, ImGuiKey.ImGuiMod_Alt, (modifiers & SDL_KMOD_ALT) != 0);
        ImGuiIO_AddKeyEvent(io, ImGuiKey.ImGuiMod_Super, (modifiers & SDL_KMOD_GUI) != 0);

        var key = ImGuiKeys.Get((KeyboardKey)(uint)e.key, e.scancode);
        if (key != ImGuiKey.ImGuiKey_None)
        {
            ImGuiIO_AddKeyEvent(io, key, (bool)e.down);
        }
    }

    // The cursor is ImGui's while the mouse is over it, such as arrows at a window's edge, and the game's otherwise
    private void UpdateCursor(ImGuiIO* io)
    {
        if (!io->WantCaptureMouse)
        {
            ShowGameCursor();
            return;
        }

        var cursor = ImGui_GetMouseCursor();
        if (cursor == _shownCursor || cursor == ImGuiMouseCursor.ImGuiMouseCursor_None)
        {
            return;
        }

        if (_shownCursor == null)
        {
            _gameCursor = SDL_GetCursor();
        }

        if (!_cursors.TryGetValue(cursor, out var handle))
        {
            handle = (IntPtr)SDL_CreateSystemCursor(GetSystemCursor(cursor));
            _cursors[cursor] = handle;
        }

        _ = SDL_SetCursor((SDL_Cursor*)handle);
        _shownCursor = cursor;
    }

    private void ShowGameCursor()
    {
        if (_shownCursor != null)
        {
            _ = SDL_SetCursor(_gameCursor);
            _shownCursor = null;
        }
    }

    private static SDL_SystemCursor GetSystemCursor(ImGuiMouseCursor cursor)
    {
        return cursor switch
        {
            ImGuiMouseCursor.ImGuiMouseCursor_TextInput => SDL_SystemCursor.SDL_SYSTEM_CURSOR_TEXT,
            ImGuiMouseCursor.ImGuiMouseCursor_ResizeAll => SDL_SystemCursor.SDL_SYSTEM_CURSOR_MOVE,
            ImGuiMouseCursor.ImGuiMouseCursor_ResizeNS => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NS_RESIZE,
            ImGuiMouseCursor.ImGuiMouseCursor_ResizeEW => SDL_SystemCursor.SDL_SYSTEM_CURSOR_EW_RESIZE,
            ImGuiMouseCursor.ImGuiMouseCursor_ResizeNESW => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NESW_RESIZE,
            ImGuiMouseCursor.ImGuiMouseCursor_ResizeNWSE => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NWSE_RESIZE,
            ImGuiMouseCursor.ImGuiMouseCursor_Hand => SDL_SystemCursor.SDL_SYSTEM_CURSOR_POINTER,
            ImGuiMouseCursor.ImGuiMouseCursor_Wait => SDL_SystemCursor.SDL_SYSTEM_CURSOR_WAIT,
            ImGuiMouseCursor.ImGuiMouseCursor_Progress => SDL_SystemCursor.SDL_SYSTEM_CURSOR_PROGRESS,
            ImGuiMouseCursor.ImGuiMouseCursor_NotAllowed => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NOT_ALLOWED,
            _ => SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT
        };
    }

    [LoggerMessage(
        LogEventId.NativeLibraryMissing,
        LogLevel.Warning,
        "The native ImGui library, dcimgui, isn't there or can't be loaded, so there's no ImGui overlay. Release builds leave it out, unless the project sets IsEnabledImGui to true.")]
    private static partial void LogNativeLibraryMissing(ILogger logger);

    [LoggerMessage(
        LogEventId.SettingsNotSaved,
        LogLevel.Warning,
        "The positions of ImGui's windows aren't saved, because the folder for {Path} can't be created: {Reason}")]
    private static partial void LogSettingsNotSaved(
        ILogger logger,
        string path,
        string reason);
}
