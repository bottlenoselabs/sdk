// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.ImGui;

internal sealed unsafe class ImGuiWindows : IDisposable
{
    private readonly GpuDevice _device;
    private readonly Window _mainWindow;
    private readonly Dictionary<uint, Window> _outsideWindows = [];
    private GCHandle _handle;

    public ImGuiWindows(GpuDevice device, Window mainWindow)
    {
        _device = device;
        _mainWindow = mainWindow;
        _handle = GCHandle.Alloc(this);

        var io = ImGui_GetIO();
        io->BackendPlatformUserData = (void*)GCHandle.ToIntPtr(_handle);
        var viewport = ImGui_GetMainViewport();
        viewport->PlatformHandle = mainWindow.HandleTyped;

        var videoDriver = Marshal.PtrToStringUTF8(SDL_GetCurrentVideoDriver());
        IsEnabled = videoDriver is "windows" or "cocoa" or "x11";
        if (!IsEnabled)
        {
            return;
        }

        io->ConfigFlags |= ImGuiConfigFlags.ImGuiConfigFlags_ViewportsEnable;
        io->BackendFlags |= ImGuiBackendFlags.ImGuiBackendFlags_PlatformHasViewports | ImGuiBackendFlags.ImGuiBackendFlags_RendererHasViewports;
        var platform = ImGui_GetPlatformIO();
        platform->Platform_CreateWindow = new FnPtr_ImGuiViewportPtr_Void(&CreateWindow);
        platform->Platform_DestroyWindow = new FnPtr_ImGuiViewportPtr_Void(&DestroyWindow);
        platform->Platform_ShowWindow = new FnPtr_ImGuiViewportPtr_Void(&ShowWindow);
        platform->Platform_SetWindowPos = new FnPtr_ImGuiViewportPtr_SystemNumericsVector2_Void(&SetWindowPosition);
        platform->Platform_SetWindowSize = new FnPtr_ImGuiViewportPtr_SystemNumericsVector2_Void(&SetWindowSize);
        platform->Platform_SetWindowFocus = new FnPtr_ImGuiViewportPtr_Void(&SetWindowFocus);
        platform->Platform_GetWindowFocus = GetFunctionPointer(&GetWindowFocus);
        platform->Platform_GetWindowMinimized = GetFunctionPointer(&GetWindowMinimized);
        platform->Platform_SetWindowTitle = new FnPtr_ImGuiViewportPtr_CString_Void(&SetWindowTitle);
        platform->Platform_SetWindowAlpha = new FnPtr_ImGuiViewportPtr_Float_Void(&SetWindowOpacity);

        ImGuiPlatformIO_SetPlatform_GetWindowPos(new FnPtr_ImGuiViewportPtr_SystemNumericsVector2Ptr_Void(&GetWindowPosition));
        ImGuiPlatformIO_SetPlatform_GetWindowSize(new FnPtr_ImGuiViewportPtr_SystemNumericsVector2Ptr_Void(&GetWindowSize));
        ImGuiPlatformIO_SetPlatform_GetWindowFramebufferScale(new FnPtr_ImGuiViewportPtr_SystemNumericsVector2Ptr_Void(&GetWindowPixelDensity));
        UpdateMonitors();
    }

    public bool IsEnabled { get; }

    public bool HasOutsideWindows => _outsideWindows.Count > 0;

    public ImGuiViewport* FindViewport(SDL_WindowID windowId)
    {
        var window = SDL_GetWindowFromID(windowId);
        return window == null ? null : ImGui_FindViewportByPlatformHandle(window);
    }

    public Vector2 GetPosition(
        SDL_WindowID windowId,
        float x,
        float y)
    {
        var position = new Vector2(x, y);
        return IsEnabled ? position + GetPosition(SDL_GetWindowFromID(windowId)) : position;
    }

    public void UpdateMonitors()
    {
        if (!IsEnabled)
        {
            return;
        }

        int count;
        var displays = SDL_GetDisplays(&count);
        if (displays == null)
        {
            return;
        }

        var monitors = &ImGui_GetPlatformIO()->Monitors;
        if (monitors->Capacity < count)
        {
            ImGui_MemFree(monitors->Data);
            monitors->Data = (ImGuiPlatformMonitor*)ImGui_MemAlloc((ulong)(count * sizeof(ImGuiPlatformMonitor)));
            monitors->Capacity = count;
        }

        monitors->Size = 0;
        for (var i = 0; i < count; i++)
        {
            SDL_Rect bounds;
            var scale = SDL_GetDisplayContentScale(displays[i]);
            if (scale <= 0 || !SDL_GetDisplayBounds(displays[i], &bounds))
            {
                continue;
            }

            SDL_Rect usableBounds;
            if (!SDL_GetDisplayUsableBounds(displays[i], &usableBounds) || usableBounds.w <= 0 || usableBounds.h <= 0)
            {
                usableBounds = bounds;
            }

            monitors->Data[monitors->Size++] = new ImGuiPlatformMonitor
            {
                MainPos = new Vector2(bounds.x, bounds.y),
                MainSize = new Vector2(bounds.w, bounds.h),
                WorkPos = new Vector2(usableBounds.x, usableBounds.y),
                WorkSize = new Vector2(usableBounds.w, usableBounds.h),
                DpiScale = scale
            };
        }

        SDL_free(displays);
    }

    public bool IsOnlyOtherWindowOutside()
    {
        int count;
        var windows = SDL_GetWindows(&count);
        var gameWindowCount = 0;
        for (var i = 0; i < count; i++)
        {
            var isHidden = ((ulong)SDL_GetWindowFlags(windows[i]) & SDL_WINDOW_HIDDEN) != 0;
            if (!isHidden && !_outsideWindows.ContainsKey(SDL_GetWindowID(windows[i]).Data))
            {
                gameWindowCount++;
            }
        }

        SDL_free(windows);
        return HasOutsideWindows && gameWindowCount <= 1;
    }

    public void DrawOutsideWindows(ImGuiRenderer renderer, GpuCommandBuffer commandBuffer)
    {
        var viewports = ImGui_GetPlatformIO()->Viewports;
        for (var i = 0; i < viewports.Size; i++)
        {
            var viewport = viewports.Data[i];
            if ((viewport->Flags & ImGuiViewportFlags.ImGuiViewportFlags_IsMinimized) == 0 &&
                viewport->DrawData != null &&
                TryGetOutsideWindow(viewport, out var window) &&
                window.IsClaimed &&
                commandBuffer.TryGetSwapchainTexture(window, out var texture))
            {
                renderer.Draw(viewport->DrawData, commandBuffer, texture, GpuRenderTargetLoadOperation.Clear);
            }
        }
    }

    public void Dispose()
    {
        ImGui_DestroyPlatformWindows();
        foreach (var window in _outsideWindows.Values)
        {
            Close(window);
        }

        _outsideWindows.Clear();
        ImGui_GetIO()->BackendPlatformUserData = null;
        ImGui_GetMainViewport()->PlatformHandle = null;
        _handle.Free();
    }

    private static ImGuiWindows Current => (ImGuiWindows)GCHandle.FromIntPtr((IntPtr)ImGui_GetIO()->BackendPlatformUserData).Target!;

    private bool TryGetOutsideWindow(ImGuiViewport* viewport, [NotNullWhen(true)] out Window? window)
    {
        return _outsideWindows.TryGetValue(SDL_GetWindowID((SDL_Window*)viewport->PlatformHandle).Data, out window);
    }

    private void Open(ImGuiViewport* viewport)
    {
        using var options = new WindowOptions
        {
            Width = Math.Max((int)viewport->Size.X, 1),
            Height = Math.Max((int)viewport->Size.Y, 1),
            IsStartingHidden = true,
            IsBorderless = (viewport->Flags & ImGuiViewportFlags.ImGuiViewportFlags_NoDecoration) != 0,
            IsResizable = (viewport->Flags & ImGuiViewportFlags.ImGuiViewportFlags_NoDecoration) == 0,
            IsUtility = (viewport->Flags & ImGuiViewportFlags.ImGuiViewportFlags_NoTaskBarIcon) != 0,
            IsAlwaysOnTop = (viewport->Flags & ImGuiViewportFlags.ImGuiViewportFlags_TopMost) != 0,
            IsEnabledHighPixelDensity = ((ulong)SDL_GetWindowFlags(_mainWindow.HandleTyped) & SDL_WINDOW_HIGH_PIXEL_DENSITY) != 0
        };
        var window = Application.Current.CreateWindow(options);
        _outsideWindows.Add(SDL_GetWindowID(window.HandleTyped).Data, window);
        viewport->PlatformHandle = window.HandleTyped;

        if (!OperatingSystem.IsMacOS())
        {
            _ = SDL_SetWindowParent(window.HandleTyped, _mainWindow.HandleTyped);
        }

        _ = window.TrySetPosition((int)viewport->Pos.X, (int)viewport->Pos.Y);
        _ = _device.TryClaimWindow(window);
    }

    private void Close(Window window)
    {
        _device.ReleaseWindow(window);
        window.Dispose();
    }

    private static Vector2 GetPosition(SDL_Window* window)
    {
        int x, y;
        return SDL_GetWindowPosition(window, &x, &y) ? new Vector2(x, y) : Vector2.Zero;
    }

    private static SDL_Window* GetHandle(ImGuiViewport* viewport)
    {
        return (SDL_Window*)viewport->PlatformHandle;
    }

    private static FnPtr_ImGuiViewportPtr_CBool GetFunctionPointer(delegate* unmanaged[Cdecl]<ImGuiViewport*, byte> function)
    {
        return new FnPtr_ImGuiViewportPtr_CBool((delegate* unmanaged[Cdecl]<ImGuiViewport*, bottlenoselabs.Bindings.Runtime.CBool>)function);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void CreateWindow(ImGuiViewport* viewport)
    {
        try
        {
            Current.Open(viewport);
        }
        catch (NativeFunctionFailedException)
        {
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void DestroyWindow(ImGuiViewport* viewport)
    {
        var windows = Current;
        if (windows.TryGetOutsideWindow(viewport, out var window))
        {
            windows._outsideWindows.Remove(SDL_GetWindowID(window.HandleTyped).Data);
            windows.Close(window);
        }

        viewport->PlatformHandle = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ShowWindow(ImGuiViewport* viewport)
    {
        if (Application.Current.IsHidden)
        {
            return;
        }

        var isActivated = OperatingSystem.IsMacOS() || (viewport->Flags & ImGuiViewportFlags.ImGuiViewportFlags_NoFocusOnAppearing) == 0;
        _ = SDL_SetHint(SDL_HINT_WINDOW_ACTIVATE_WHEN_SHOWN, isActivated ? "1"u8 : "0"u8);
        _ = SDL_ShowWindow(GetHandle(viewport));
        _ = SDL_ResetHint(SDL_HINT_WINDOW_ACTIVATE_WHEN_SHOWN);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetWindowPosition(ImGuiViewport* viewport, Vector2 position)
    {
        _ = SDL_SetWindowPosition(GetHandle(viewport), (int)position.X, (int)position.Y);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void GetWindowPosition(ImGuiViewport* viewport, Vector2* position)
    {
        *position = GetPosition(GetHandle(viewport));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetWindowSize(ImGuiViewport* viewport, Vector2 size)
    {
        _ = SDL_SetWindowSize(GetHandle(viewport), (int)size.X, (int)size.Y);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void GetWindowSize(ImGuiViewport* viewport, Vector2* size)
    {
        int width, height;
        *size = SDL_GetWindowSize(GetHandle(viewport), &width, &height) ? new Vector2(width, height) : Vector2.Zero;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void GetWindowPixelDensity(ImGuiViewport* viewport, Vector2* density)
    {
        var value = SDL_GetWindowPixelDensity(GetHandle(viewport));
        *density = new Vector2(value > 0 ? value : 1);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetWindowFocus(ImGuiViewport* viewport)
    {
        if (!Application.Current.IsHidden)
        {
            _ = SDL_RaiseWindow(GetHandle(viewport));
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte GetWindowFocus(ImGuiViewport* viewport)
    {
        return ((ulong)SDL_GetWindowFlags(GetHandle(viewport)) & SDL_WINDOW_INPUT_FOCUS) != 0 ? (byte)1 : (byte)0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte GetWindowMinimized(ImGuiViewport* viewport)
    {
        return ((ulong)SDL_GetWindowFlags(GetHandle(viewport)) & SDL_WINDOW_MINIMIZED) != 0 ? (byte)1 : (byte)0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetWindowTitle(ImGuiViewport* viewport, bottlenoselabs.Bindings.Runtime.CString title)
    {
        _ = SDL_SetWindowTitle(GetHandle(viewport), (byte*)(IntPtr)title);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetWindowOpacity(ImGuiViewport* viewport, float opacity)
    {
        _ = SDL_SetWindowOpacity(GetHandle(viewport), opacity);
    }
}
