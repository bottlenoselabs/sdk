// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.ImGui;

// What ImGui calls to use the clipboard and to type. It calls these with the overlay's context as the current one
internal static unsafe class ImGuiPlatform
{
    public static void Connect()
    {
        var platform = ImGui_GetPlatformIO();
        platform->Platform_GetClipboardTextFn = new FnPtr_ImGuiContextPtr_CString(&GetClipboardText);
        platform->Platform_SetClipboardTextFn = new FnPtr_ImGuiContextPtr_CString_Void(&SetClipboardText);
        platform->Platform_SetImeDataFn = new FnPtr_ImGuiContextPtr_ImGuiViewportPtr_ImGuiPlatformImeDataPtr_Void(&SetTextInput);
    }

    public static void Disconnect()
    {
        var platform = ImGui_GetPlatformIO();
        StopTextInput(platform);
        Marshal.FreeCoTaskMem((IntPtr)platform->Platform_ClipboardUserData);
        platform->Platform_ClipboardUserData = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static bottlenoselabs.Bindings.Runtime.CString GetClipboardText(ImGuiContext* context)
    {
        // ImGui still reads the text after this returns: free it the next time
        var platform = ImGui_GetPlatformIO();
        Marshal.FreeCoTaskMem((IntPtr)platform->Platform_ClipboardUserData);
        platform->Platform_ClipboardUserData = (void*)Marshal.StringToCoTaskMemUTF8(Clipboard.GetText());
        return (byte*)platform->Platform_ClipboardUserData;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetClipboardText(ImGuiContext* context, bottlenoselabs.Bindings.Runtime.CString text)
    {
        _ = Clipboard.TrySetText(Marshal.PtrToStringUTF8((IntPtr)text) ?? string.Empty);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetTextInput(
        ImGuiContext* context,
        ImGuiViewport* viewport,
        ImGuiPlatformImeData* data)
    {
        // The window that's typed in is kept, to stop it there: it can be the game's, or one outside of it
        var platform = ImGui_GetPlatformIO();
        var window = viewport == null ? null : (SDL_Window*)viewport->PlatformHandle;
        var isTyping = window != null && (data->WantVisible || data->WantTextInput);
        if (!isTyping || window != platform->Platform_ImeUserData)
        {
            StopTextInput(platform);
        }

        if (!isTyping)
        {
            return;
        }

        // Where the operating system shows its suggestions, such as for typing Japanese
        SDL_Rect area;
        area.x = (int)(data->InputPos.X - viewport->Pos.X);
        area.y = (int)(data->InputPos.Y - viewport->Pos.Y);
        area.w = 1;
        area.h = (int)data->InputLineHeight;
        _ = SDL_SetTextInputArea(window, &area, 0);
        _ = SDL_StartTextInput(window);
        platform->Platform_ImeUserData = window;
    }

    private static void StopTextInput(ImGuiPlatformIO* platform)
    {
        // Not if the window was closed since
        if (platform->Platform_ImeUserData != null && ImGui_FindViewportByPlatformHandle(platform->Platform_ImeUserData) != null)
        {
            _ = SDL_StopTextInput((SDL_Window*)platform->Platform_ImeUserData);
        }

        platform->Platform_ImeUserData = null;
    }
}
