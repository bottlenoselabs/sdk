// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public abstract partial class Application
{
    private const string CommandCategory = "Command";

    private readonly Commands _commands = new();
    private readonly ImmutableArray<string> _startCommands;
    private bool _isOwnCommandsAdded;

    public Commands Commands
    {
        get
        {
            AddOwnCommands();
            return _commands;
        }
    }

    public LogHistory LogHistory { get; } = new();

    public bool TryRunCommand(string line, out string output)
    {
        ArgumentNullException.ThrowIfNull(line);
        LogCommand(LogLevel.Information, $"> {line}");
        var isRun = Commands.TryRun(line, out output);
        if (output.Length > 0)
        {
            LogCommand(isRun ? LogLevel.Information : LogLevel.Warning, output);
        }

        return isRun;
    }

    protected virtual bool OnPreviewEvent(in SDL_Event e)
    {
        return false;
    }

    private void AddOwnCommands()
    {
        if (_isOwnCommandsAdded)
        {
            return;
        }

        _isOwnCommandsAdded = true;
        if (this is ICommandProvider provider)
        {
            _commands.Add(provider);
        }
    }

    private void RunStartCommands()
    {
        var lines = _inputReplay != null ? _inputReplay.Recording.StartCommands : _startCommands;
        foreach (var line in lines)
        {
            _inputRecorder?.RecordStartCommand(line);
            _ = TryRunCommand(line, out _);
        }
    }

    private void LogCommand(LogLevel level, string message)
    {
        _logFile?.Write(level, CommandCategory, message);
        LogHistory.Add(level, CommandCategory, message);
    }
}
