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

    public CommandResult RunCommand(string line)
    {
        LogCommand(LogLevel.Information, $"> {line}");
        var result = Commands.Run(line);
        if (result.IsProblem)
        {
            LogCommand(LogLevel.Warning, result.Problem.Message);
        }
        else if (result.Output.Length > 0)
        {
            LogCommand(LogLevel.Information, result.Output);
        }

        return result;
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
        if (Commands.IsEnabledDeveloperCommands)
        {
            _commands.Add(Translations.CreateCommand());
            _commands.Add(CreateCaptureFrameCommand());
            _commands.Add(CreateMemoryCommand());
            _commands.Add(CreateMemoryTraceCommand());
        }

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
            _ = RunCommand(line);
        }
    }

    private void LogCommand(LogLevel level, string message)
    {
        _logFile?.Write(level, CommandCategory, message);
        LogHistory.Add(level, CommandCategory, message);
    }
}
