// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     Starts the process of a game, and keeps what it logs.
/// </summary>
internal sealed class GameProcess : IDisposable
{
    private readonly Process _process;
    private readonly List<string> _output = [];

    private GameProcess(Process process)
    {
        _process = process;
    }

    public bool HasExited => _process.HasExited;

    public int ExitCode => _process.ExitCode;

    public ImmutableArray<string> Output
    {
        get
        {
            lock (_output)
            {
                return [.. _output];
            }
        }
    }

    public static GameProcess Start(
        string filePath,
        GameDriverOptions options,
        string pipeName)
    {
        // A game that was built but not published can be just a .dll
        var isAssembly = Path.GetExtension(filePath).Equals(".dll", StringComparison.OrdinalIgnoreCase);
        var startInfo = new ProcessStartInfo(isAssembly ? "dotnet" : filePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = options.WorkingDirectory ?? string.Empty
        };
        if (isAssembly)
        {
            startInfo.ArgumentList.Add(filePath);
        }

        foreach (var argument in options.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in options.Environment)
        {
            startInfo.Environment[name] = value;
        }

        startInfo.Environment[TestProtocol.PipeNameVariable] = pipeName;

        var process = new Process { StartInfo = startInfo };
        var gameProcess = new GameProcess(process);
        process.OutputDataReceived += gameProcess.OnOutput;
        process.ErrorDataReceived += gameProcess.OnOutput;
        try
        {
            process.Start();
        }
        catch
        {
            process.Dispose();
            throw;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return gameProcess;
    }

    /// <summary>
    ///     Waits for the process to exit, and for the last of what it logs.
    /// </summary>
    public bool WaitForExit(TimeSpan timeout)
    {
        if (!_process.WaitForExit(timeout))
        {
            return false;
        }

        // Only this waits for the output too. A process that the game started and left behind can hold it open, so not for long
        using var outputTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            _process.WaitForExitAsync(outputTimeout.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            // What's there is enough
        }

        return true;
    }

    public void Kill()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It just exited
        }
    }

    public void Dispose()
    {
        _process.Dispose();
    }

    private void OnOutput(object sender, DataReceivedEventArgs e)
    {
        if (e.Data != null)
        {
            lock (_output)
            {
                _output.Add(e.Data);
            }
        }
    }
}
