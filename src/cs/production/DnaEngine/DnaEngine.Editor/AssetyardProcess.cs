// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace bottlenoselabs.GameEngine.Editor;

// `assetyard watch --json`, while the game runs. It stops by itself when its input is closed, which also happens when the game crashes
internal sealed class AssetyardProcess : IDisposable
{
    private static readonly TimeSpan StopTime = TimeSpan.FromSeconds(2);

    private readonly Process _process;
    private readonly ConcurrentQueue<AssetyardEvent> _events = new();

    private AssetyardProcess(Process process)
    {
        _process = process;
    }

    public bool IsRunning => !_process.HasExited;

    public int ExitCode => _process.ExitCode;

    // Returns null and why if it can't be started
    public static AssetyardProcess? Start(
        IReadOnlyList<string> command,
        string projectFolder,
        out string? error)
    {
        var startInfo = new ProcessStartInfo(command[0])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = projectFolder // Where `dotnet` looks for the version that the repository pins
        };
        foreach (var argument in (string[])[.. command.Skip(1), "watch", "--json", projectFolder])
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo };
#pragma warning disable CA2000 // The caller disposes it; if it can't be started, there's only the process to dispose
        var assetyard = new AssetyardProcess(process);
#pragma warning restore CA2000
        process.OutputDataReceived += (_, e) => assetyard.Read(e.Data);
        process.ErrorDataReceived += (_, e) => assetyard.ReadError(e.Data);
        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            process.Dispose();
            error = $"{command[0]} can't be started: {e.Message}";
            return null;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        error = null;
        return assetyard;
    }

    public bool TryTakeEvent([NotNullWhen(true)] out AssetyardEvent? e)
    {
        return _events.TryDequeue(out e);
    }

    public void Cook(string rawPath)
    {
        try
        {
            _process.StandardInput.WriteLine(JsonSerializer.Serialize(new CookRequest(rawPath), AssetyardJsonContext.Default.CookRequest));
            _process.StandardInput.Flush();
        }
        catch (IOException)
        {
            // It just stopped, which the panel shows
        }
    }

    public void Dispose()
    {
        try
        {
            _process.StandardInput.Close();
        }
        catch (IOException)
        {
            // Already stopped
        }

        // It finishes what it's cooking first, which can take long with Blender
        if (!_process.WaitForExit(StopTime))
        {
            _process.Kill(entireProcessTree: true);
        }

        _process.Dispose();
    }

    // On another thread
    private void Read(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        try
        {
            if (JsonSerializer.Deserialize(line, AssetyardJsonContext.Default.AssetyardEvent) is { } e)
            {
                _events.Enqueue(e);
            }
        }
        catch (JsonException)
        {
            ReadError(line); // Not from Assetyard, or from a version without --json: how to use it
        }
    }

    private void ReadError(string? line)
    {
        if (!string.IsNullOrWhiteSpace(line))
        {
            _events.Enqueue(new AssetyardEvent("message", Message: line, IsError: true));
        }
    }
}
