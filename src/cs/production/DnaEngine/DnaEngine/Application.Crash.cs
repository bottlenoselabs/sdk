// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public unsafe partial class Application
{
    internal const int CrashExitCode = 70;

    private const int MaximumCrashErrorLength = 400;

    private const int CloseButtonId = 0;
    private const int ShowLogFileButtonId = 1;

    private readonly bool _isEnabledCrashDialog;
    private readonly bool _isHandlingUnhandledExceptions;
    private int _mainThreadId;
    private int _hasCrashed;

    internal bool IsEnabledCrashDialog => _isEnabledCrashDialog;

    internal static string GetCrashMessage(
        string product,
        Exception? exception,
        string? logFilePath)
    {
        var error = exception == null ? "An error that isn't an exception." : $"{exception.GetType().Name}: {exception.Message}";
        if (error.Length > MaximumCrashErrorLength)
        {
            error = string.Concat(error.AsSpan(0, MaximumCrashErrorLength), "…");
        }

        var message = $"{product} has to close because of an error.\n\n{error}";
        return logFilePath == null ? message : $"{message}\n\nIts log file has what happened:\n{logFilePath}";
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (Interlocked.Exchange(ref _hasCrashed, 1) != 0)
        {
            return;
        }

        _inputRecorder?.Flush();
        var exception = e.ExceptionObject as Exception;
        if (exception != null)
        {
            _logFile?.WriteUnhandledException(exception);
        }

        if (!_isEnabledCrashDialog || Environment.CurrentManagedThreadId != _mainThreadId || !TryShowCrashDialog(exception))
        {
            return;
        }

        Console.Error.WriteLine($"Unhandled exception. {e.ExceptionObject}");
        Environment.Exit(CrashExitCode);
    }

    private bool TryShowCrashDialog(Exception? exception)
    {
        try
        {
            SDL.Interop.Initialize();

            foreach (var window in WindowsById.Values)
            {
                _ = SDL_HideWindow(window.HandleTyped);
            }

            var buttonId = ShowCrashMessageBox(GetCrashMessage(_product, exception, LogFilePath));
            if (buttonId == ShowLogFileButtonId)
            {
                ShowLogFileFolder();
            }

            return buttonId >= 0;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }
    }

    private int ShowCrashMessageBox(string message)
    {
        var title = Marshal.StringToCoTaskMemUTF8(_product);
        var text = Marshal.StringToCoTaskMemUTF8(message);
        try
        {
            var buttons = stackalloc SDL_MessageBoxButtonData[2];
            var buttonCount = 0;
            var hasLogFile = LogFilePath != null;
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

    private void ShowLogFileFolder()
    {
        var url = Marshal.StringToCoTaskMemUTF8(new Uri(Path.GetDirectoryName(LogFilePath)!).AbsoluteUri);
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
