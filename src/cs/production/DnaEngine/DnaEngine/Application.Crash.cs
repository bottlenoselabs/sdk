// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public unsafe partial class Application
{
    /// <summary>
    ///     The exit code of an application that an exception ended, after the crash dialog: <c>EX_SOFTWARE</c> in BSD's <c>sysexits.h</c>, an
    ///     internal software error.
    /// </summary>
    internal const int CrashExitCode = 70;

    // Of an error's type and message in the dialog, which is no place for all of a long one. The log file has it
    private const int MaximumCrashErrorLength = 400;

    private const int CloseButtonId = 0;
    private const int ShowLogFileButtonId = 1;

    private readonly bool _isEnabledCrashDialog;
    private readonly bool _isHandlingUnhandledExceptions;
    private int _mainThreadId;
    private int _hasCrashed;

    /// <summary>
    ///     Gets a value indicating whether a dialog tells the player that the application has to close, when an exception ends it. See
    ///     <see cref="ApplicationOptions.IsEnabledCrashDialog" />.
    /// </summary>
    internal bool IsEnabledCrashDialog => _isEnabledCrashDialog;

    // What the dialog says, for a player who might send the log file to whoever made the application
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

    // On the thread of the exception, before .NET ends the process
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        // Once, also when another thread throws while the dialog is shown
        if (Interlocked.Exchange(ref _hasCrashed, 1) != 0)
        {
            return;
        }

        // So that a replay has the event of the frame that caused it
        _inputRecorder?.Flush();
        var exception = e.ExceptionObject as Exception;
        if (exception != null)
        {
            _logFile?.WriteUnhandledException(exception);
        }

        // Only on the application's own thread: on macOS, SDL shows the dialog on that thread, which could be waiting for this one
        if (!_isEnabledCrashDialog || Environment.CurrentManagedThreadId != _mainThreadId || !TryShowCrashDialog(exception))
        {
            return;
        }

        // .NET writes it before it ends the process, which it doesn't when the process ends here. Then the operating system doesn't also
        // tell the player that the application crashed
        Console.Error.WriteLine($"Unhandled exception. {e.ExceptionObject}");
        Environment.Exit(CrashExitCode);
    }

    // Returns whether the dialog was shown. SDL shows none with its dummy video driver
    private bool TryShowCrashDialog(Exception? exception)
    {
        try
        {
            // Also before Run, which loads SDL the same way
            SDL.Interop.Initialize();

            // The application closes, and a window in fullscreen doesn't cover the dialog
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
            // Without SDL's library, such as when that's why the application ended
            return false;
        }
    }

    // Returns the button that the player chose, or -1 if there's no dialog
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

    // In Finder, Explorer, or the file manager of Linux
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
