// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class CrashDialog
{
    private const int MaximumErrorLength = 400;

    private const int CloseButtonId = 0;
    private const int ShowLogFileButtonId = 1;

    public static string GetError(Exception? exception)
    {
        return exception == null ? "An error that isn't an exception." : $"{exception.GetType().Name}: {exception.Message}";
    }

    public static string GetMessage(
        string product,
        string error,
        string? logFilePath,
        bool isClosed = false)
    {
        if (error.Length > MaximumErrorLength)
        {
            error = string.Concat(error.AsSpan(0, MaximumErrorLength), "…");
        }

        var message = isClosed
            ? $"{product} closed because of an error.\n\n{error}"
            : $"{product} has to close because of an error.\n\n{error}";
        return logFilePath == null ? message : $"{message}\n\nIts log file has what happened:\n{logFilePath}";
    }

    public static bool TryShow(
        string product,
        string message,
        string? logFilePath)
    {
        try
        {
            SDL.Interop.Initialize();
            var buttonId = ShowMessageBox(product, message, logFilePath != null);
            if (buttonId == ShowLogFileButtonId && logFilePath != null)
            {
                ShowFolder(logFilePath);
            }

            return buttonId >= 0;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }
    }

    private static int ShowMessageBox(
        string product,
        string message,
        bool hasLogFile)
    {
        var title = Marshal.StringToCoTaskMemUTF8(product);
        var text = Marshal.StringToCoTaskMemUTF8(message);
        try
        {
            var buttons = stackalloc SDL_MessageBoxButtonData[2];
            var buttonCount = 0;
            if (hasLogFile)
            {
                buttons[buttonCount++] = new SDL_MessageBoxButtonData
                {
                    flags = SDL_MESSAGEBOX_BUTTON_RETURNKEY_DEFAULT,
                    buttonID = ShowLogFileButtonId,
                    text = (CString)"Show log file"u8
                };
            }

            buttons[buttonCount++] = new SDL_MessageBoxButtonData
            {
                flags = hasLogFile ? SDL_MESSAGEBOX_BUTTON_ESCAPEKEY_DEFAULT : SDL_MESSAGEBOX_BUTTON_RETURNKEY_DEFAULT | SDL_MESSAGEBOX_BUTTON_ESCAPEKEY_DEFAULT,
                buttonID = CloseButtonId,
                text = (CString)"Close"u8
            };

            var data = new SDL_MessageBoxData
            {
                flags = SDL_MESSAGEBOX_ERROR,
                title = new CString(title),
                message = new CString(text),
                numbuttons = buttonCount,
                buttons = buttons
            };

            int buttonId;
            return SDL_ShowMessageBox(&data, &buttonId) ? buttonId : -1;
        }
        finally
        {
            Marshal.FreeCoTaskMem(title);
            Marshal.FreeCoTaskMem(text);
        }
    }

    private static void ShowFolder(string filePath)
    {
        var url = Marshal.StringToCoTaskMemUTF8(new Uri(Path.GetDirectoryName(filePath)!).AbsoluteUri);
        try
        {
            _ = SDL_OpenURL(new CString(url));
        }
        finally
        {
            Marshal.FreeCoTaskMem(url);
        }
    }
}
