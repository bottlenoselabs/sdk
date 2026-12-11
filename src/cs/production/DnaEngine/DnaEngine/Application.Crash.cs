// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Reflection;

namespace bottlenoselabs.DnaEngine;

public unsafe partial class Application
{
    internal const int CrashExitCode = 70;

    private readonly bool _isEnabledCrashDialog;
    private readonly bool _isEnabledCrashWatcher;
    private readonly bool _isHandlingUnhandledExceptions;
    private CrashWatcher? _crashWatcher;
    private int _mainThreadId;
    private int _hasCrashed;

    internal bool IsEnabledCrashDialog => _isEnabledCrashDialog;

    private static void WatchIfCrashWatcher()
    {
        if (Environment.GetEnvironmentVariable(CrashWatcherSettings.Variable) is { } settings)
        {
            Environment.Exit(CrashWatcher.Watch(settings, GetIdentity().Product));
        }
    }

    private void StartCrashWatcher()
    {
        var isWatched = _isEnabledCrashWatcher &&
                        !IsTesting &&
                        !Debugger.IsAttached &&
                        (_logFile != null || _isEnabledCrashDialog) &&
                        GetType().Assembly == Assembly.GetEntryAssembly() &&
                        CrashWatcher.IsSupported;
        if (!isWatched)
        {
            return;
        }

        var settings = new CrashWatcherSettings(Environment.ProcessId, _logFile?.StartTimestamp ?? 0, _isEnabledCrashDialog, LogFilePath);
        var started = CrashWatcher.Start(settings);
        if (!started.TryGetValue(out var crashWatcher))
        {
            LogCrashWatcherFailed(Logger, started.Error.Message);
            return;
        }

        _crashWatcher = crashWatcher;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    private void StopCrashWatcher()
    {
        if (_crashWatcher == null)
        {
            return;
        }

        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        _crashWatcher.Dispose();
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        _crashWatcher?.Dispose();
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

        if (_crashWatcher != null)
        {
            Console.Error.WriteLine($"Unhandled exception. {e.ExceptionObject}");
            _crashWatcher.TellException(CrashDialog.GetError(exception));
            Environment.Exit(CrashExitCode);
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
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }

        var message = CrashDialog.GetMessage(_product, CrashDialog.GetError(exception), LogFilePath);
        return CrashDialog.TryShow(_product, message, LogFilePath);
    }

    [LoggerMessage(LogEventId.CrashWatcherFailed, LogLevel.Warning, "The crash watcher couldn't start, so crashes on other threads and in native code aren't noticed. {Error}")]
    private static partial void LogCrashWatcherFailed(ILogger logger, string error);
}
