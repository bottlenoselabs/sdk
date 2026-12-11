// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Bindings.Runtime;

namespace bottlenoselabs.DnaEngine.ImGui;

[PublicAPI]
public sealed unsafe partial class ImGuiOverlay : Disposable
{
    public const string IsEnabledSwitch = "bottlenoselabs.DnaEngine.IsEnabledImGui";

    private static readonly bool IsEnabledValue = !AppContext.TryGetSwitch(IsEnabledSwitch, out var isEnabled) || isEnabled;

    private readonly Window _window;
    private readonly ImGuiRenderer? _renderer;
    private readonly ImGuiRenderer2D? _renderer2D;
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
        GpuDevice? device,
        Window window,
        ImGuiRenderer? renderer,
        ImGuiRenderer2D? renderer2D,
        string? settingsPath)
    {
        _window = window;
        _renderer = renderer;
        _renderer2D = renderer2D;
        _context = ImGui_CreateContext(null);
        ImGui_SetCurrentContext(_context);

        var io = ImGui_GetIO();

        _settingsPath = settingsPath == null ? IntPtr.Zero : Marshal.StringToCoTaskMemUTF8(settingsPath);
        io->IniFilename = (byte*)_settingsPath;
        io->IniSavingRate = 1;
        io->ConfigFlags |= ImGuiConfigFlags.ImGuiConfigFlags_DockingEnable;
        io->BackendFlags |= ImGuiBackendFlags.ImGuiBackendFlags_HasMouseCursors |
                            ImGuiBackendFlags.ImGuiBackendFlags_RendererHasTextures |
                            ImGuiBackendFlags.ImGuiBackendFlags_RendererHasVtxOffset;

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

    [FeatureSwitchDefinition(IsEnabledSwitch)]
    public static bool IsEnabled => IsEnabledValue;

    internal static Error NotBuiltWithImGui => new(ErrorCode.NativeLibraryMissing, "The game was built without ImGui: IsEnabledImGui is false.");

    public bool IsMouseCaptured => ImGui_GetIO()->WantCaptureMouse;

    public bool IsKeyboardCaptured => ImGui_GetIO()->WantCaptureKeyboard;

    public static Result<ImGuiOverlay> Create(
        GpuDevice device,
        Window window,
        string? settingsPath = null)
    {
        if (!IsEnabled)
        {
            return NotBuiltWithImGui;
        }

        if (window.Swapchain == null)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("ImGuiOverlay.Create is for a window that a GPU device claimed: call GpuDevice.ClaimWindow first.");
            }

            return new Error(ErrorCode.NotSupported, "The window isn't claimed by a GPU device.");
        }

        var libraryResult = LoadNativeLibrary();
        if (libraryResult.IsError)
        {
            return libraryResult.Error;
        }

        var rendererResult = ImGuiRenderer.Create(device, window.Swapchain.TextureFormat);
        if (!rendererResult.TryGetValue(out var renderer))
        {
            return rendererResult.Error;
        }

        return new ImGuiOverlay(device, window, renderer, null, TryCreateSettingsFolder(settingsPath) ? settingsPath : null);
    }

    public static Result<ImGuiOverlay> Create(Window window, string? settingsPath = null)
    {
        if (!IsEnabled)
        {
            return NotBuiltWithImGui;
        }

        if (window.Renderer == null)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("ImGuiOverlay.Create(Window) is for a window with a Renderer2D: set WindowOptions.IsEnabledCreateRenderer, or give the GPU device that claimed the window.");
            }

            return new Error(ErrorCode.NotSupported, "The window has no Renderer2D.");
        }

        var libraryResult = LoadNativeLibrary();
        if (libraryResult.IsError)
        {
            return libraryResult.Error;
        }

        var renderer = new ImGuiRenderer2D(window.Renderer.HandleTyped);
        return new ImGuiOverlay(null, window, null, renderer, TryCreateSettingsFolder(settingsPath) ? settingsPath : null);
    }

    public ImTextureRef GetTexture(GpuTexture texture)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("ImGuiOverlay.GetTexture is for an overlay that isn't disposed, and this one was disposed.");
            return default;
        }

        if (Checks.IsEnabled && texture.IsDisposed)
        {
            Checks.Fail("ImGuiOverlay.GetTexture is for a texture that isn't disposed, and this one was disposed.");
            return default;
        }

        if (Checks.IsEnabled && ((texture.Usages & GpuTextureUsages.Sampler) == 0 || texture.Type != GpuTextureType.TwoDimensional))
        {
            Checks.Fail($"ImGuiOverlay.GetTexture shows a two-dimensional texture with GpuTextureUsages.Sampler, not a {texture.Type} texture with {texture.Usages}.");
            return default;
        }

        if (_renderer == null)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("ImGuiOverlay.GetTexture shows a GPU texture, and this overlay draws with a Renderer2D.");
            }

            return default;
        }

        return new ImTextureRef { _TexID = _renderer.AddGameTexture(texture) };
    }

    public void HandleEvent(in SDL_Event e)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("ImGuiOverlay.HandleEvent is for an overlay that isn't disposed, and this one was disposed.");
            return;
        }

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

    public void BeginFrame(TimeSpan deltaTime)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("ImGuiOverlay.BeginFrame is for an overlay that isn't disposed, and this one was disposed.");
            return;
        }

        if (_isFrameBegun)
        {
            EndFrame();
        }

        _renderer?.ClearGameTextures();
        var io = ImGui_GetIO();
        io->DisplaySize = new Vector2(_window.Size.Width, _window.Size.Height);
        io->DisplayFramebufferScale = new Vector2(SDL_GetWindowPixelDensity(_window.HandleTyped));
        io->DeltaTime = Math.Max((float)deltaTime.TotalSeconds, 0.00001f);
        UpdateMouse(io);
        UpdateCursor(io);
        ImGui_NewFrame();
        _isFrameBegun = true;
    }

    public void Draw(GpuCommandBuffer commandBuffer, GpuTexture? target)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("ImGuiOverlay.Draw is for an overlay that isn't disposed, and this one was disposed.");
            return;
        }

        if (_renderer == null)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("ImGuiOverlay.Draw(GpuCommandBuffer, GpuTexture) is for an overlay made with a GPU device, and this one draws with a Renderer2D: call Draw(Renderer2D).");
            }

            return;
        }

        if (!CheckFrameBegun())
        {
            return;
        }

        EndFrame();
        if (target != null)
        {
            _renderer.Draw(ImGui_GetDrawData(), commandBuffer, target, GpuRenderTargetLoadOperation.Load);
        }

        _windows.DrawOutsideWindows(_renderer, commandBuffer);
    }

    public void Draw(Renderer2D renderer)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("ImGuiOverlay.Draw is for an overlay that isn't disposed, and this one was disposed.");
            return;
        }

        if (_renderer2D == null || renderer != _window.Renderer)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("ImGuiOverlay.Draw(Renderer2D) is for the renderer of the window that the overlay was made for, with ImGuiOverlay.Create(Window).");
            }

            return;
        }

        if (!CheckFrameBegun())
        {
            return;
        }

        EndFrame();
        _renderer2D.Draw(ImGui_GetDrawData());
    }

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

        var textures = ImGui_GetPlatformIO()->Textures;
        for (var i = 0; i < textures.Size; i++)
        {
            ImTextureData_SetTexID(textures.Data[i], 0);
            ImTextureData_SetStatus(textures.Data[i], ImTextureStatus.ImTextureStatus_Destroyed);
        }

        _renderer?.Dispose();
        _renderer2D?.Dispose();
        ImGui_DestroyContext(_context);
        Marshal.FreeCoTaskMem(_settingsPath);
    }

    private static Result LoadNativeLibrary()
    {
        if (!bottlenoselabs.ImGui.Interop.TryInitialize())
        {
            LogNativeLibraryMissing(Application.Current.Logger);
            return new Error(ErrorCode.NativeLibraryMissing, "The native ImGui library, dcimgui, isn't there or can't be loaded.");
        }

        return Result.Success;
    }

    private bool CheckFrameBegun()
    {
        if (_isFrameBegun)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("ImGuiOverlay.Draw draws a frame that was begun: call BeginFrame first.");
        }

        return false;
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
        "The native ImGui library, dcimgui, isn't there or can't be loaded, so there's no ImGui overlay.")]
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
