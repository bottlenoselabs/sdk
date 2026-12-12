// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections;
using System.IO.Pipes;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe partial class CrashWatcher : IDisposable
{
    private const string ExitedMessage = "exited";
    private const string ExceptionMessage = "exception";

    private readonly AnonymousPipeServerStream? _control;
    private readonly SDL_Process* _process;
    private int _hasTold;
    private int _isDisposed;

    private CrashWatcher(AnonymousPipeServerStream control)
    {
        _control = control;
    }

    private CrashWatcher(SDL_Process* process)
    {
        _process = process;
    }

    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();

    public static Result<CrashWatcher> Start(CrashWatcherSettings settings)
    {
        var argumentsResult = GetArguments();
        if (!argumentsResult.TryGetValue(out var arguments))
        {
            return argumentsResult.Error;
        }

        return OperatingSystem.IsWindows()
            ? StartOnWindows(arguments, settings.Format())
            : StartOnPosix(arguments, settings.Format());
    }

    public void TellExited()
    {
        Tell(ExitedMessage);
    }

    public void TellException(string error)
    {
        Tell($"{ExceptionMessage}\n{error}");
    }

    public void Dispose()
    {
        TellExited();
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
        {
            return;
        }

        _control?.Dispose();
        if (_process != null)
        {
            _ = Interlocked.CompareExchange(ref _windowsCrashWatcher, null, this);
            SDL_DestroyProcess(_process);
        }
    }

    private void Tell(string message)
    {
        if (Interlocked.Exchange(ref _hasTold, 1) == 0)
        {
            Send(Encoding.UTF8.GetBytes(message));
        }
    }

    private void Send(ReadOnlySpan<byte> bytes)
    {
        if (_control != null)
        {
            try
            {
                _control.Write(bytes);
                _control.Flush();
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
            }

            return;
        }

        var input = SDL_GetProcessInput(_process);
        if (input == null)
        {
            return;
        }

        fixed (byte* pointer = bytes)
        {
            _ = SDL_WriteIO(input, pointer, (ulong)bytes.Length);
        }
    }

    private static Result<string[]> GetArguments()
    {
        var processPath = Environment.ProcessPath;
        if (processPath == null)
        {
            return new Error(ErrorCode.NotSupported, "The path of the process isn't known.");
        }

        var commandLine = Environment.GetCommandLineArgs();
        var isDotNet = Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
        string[] arguments = isDotNet ? [processPath, .. commandLine] : [processPath, .. commandLine.AsSpan(1)];
        return arguments;
    }

    private static string[] GetEnvironment(string settings)
    {
        var variables = Environment.GetEnvironmentVariables();
        var environment = new List<string>(variables.Count + 1);
        foreach (DictionaryEntry variable in variables)
        {
            var name = (string)variable.Key;
            if (name != CrashWatcherSettings.Variable)
            {
                environment.Add($"{name}={variable.Value}");
            }
        }

        environment.Add($"{CrashWatcherSettings.Variable}={settings}");
        return [.. environment];
    }

    private static byte* AllocateString(string text, List<nint> strings)
    {
        var pointer = Marshal.StringToCoTaskMemUTF8(text);
        strings.Add(pointer);
        return (byte*)pointer;
    }

    private static byte** AllocateStrings(string[] texts, List<nint> strings)
    {
        var pointers = (byte**)Marshal.AllocCoTaskMem((texts.Length + 1) * sizeof(byte*));
        strings.Add((nint)pointers);
        for (var i = 0; i < texts.Length; i++)
        {
            pointers[i] = AllocateString(texts[i], strings);
        }

        pointers[texts.Length] = null;
        return pointers;
    }

    private static void FreeStrings(List<nint> strings)
    {
        foreach (var pointer in strings)
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }
}
