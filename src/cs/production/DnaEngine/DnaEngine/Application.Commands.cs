// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

// Commands, which the developer menu's console, the command line and tests run, and what the application logged, which the console shows
public abstract partial class Application
{
    // The category of what's typed, and what it says, in the log file and the history
    private const string CommandCategory = "Command";

    private readonly Commands _commands = new();
    private readonly ImmutableArray<string> _startCommands;
    private bool _isOwnCommandsAdded;

    /// <summary>
    ///     Gets the application's commands: those that it declares with <see cref="DeveloperCommandAttribute" /> and
    ///     <see cref="GameCommandAttribute" />, which are added when it runs, those that it adds itself, and <c>help</c>.
    /// </summary>
    public Commands Commands
    {
        get
        {
            AddOwnCommands();
            return _commands;
        }
    }

    /// <summary>
    ///     Gets the newest messages that the application logged, and the commands that were typed and what they said, as the developer menu's
    ///     console shows them.
    /// </summary>
    public LogHistory LogHistory { get; } = new();

    /// <summary>
    ///     Runs a line as if it was typed in the developer menu's console, such as <c>speed 0.5</c>, and logs it and what it said to the log
    ///     file and <see cref="LogHistory" />. Tests use <see cref="DnaEngine.Commands.TryRun(string, ReadOnlySpan{string}, out string)" />
    ///     instead, which doesn't log.
    /// </summary>
    /// <param name="line">The line: a command's name, and its arguments after it.</param>
    /// <param name="output">What the command says: its output if it ran, and why it didn't otherwise.</param>
    /// <returns><c>true</c> if a command ran; otherwise, <c>false</c>.</returns>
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

    /// <summary>
    ///     Called for each event before anything else, also before the engine, such as for something over the game that takes the keyboard
    ///     while it's open, as the developer menu does. Return <c>true</c> to take the event, so that nothing else gets it: not the engine, and
    ///     not <see cref="OnKeyDown" />, <see cref="OnEvent" /> or the others.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns><c>true</c> to take the event; otherwise, <c>false</c>.</returns>
    protected virtual bool OnPreviewEvent(in SDL_Event e)
    {
        return false;
    }

    // Before OnStart, once: those of the application itself, which the source generator wrote. Not in the constructor, before the derived
    // class's own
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

    // After OnStart, before the first frame. A replay runs those of the recorded run, so that it goes as the run did
    private void RunStartCommands()
    {
        var lines = _inputReplay != null ? _inputReplay.Recording.StartCommands : _startCommands;
        foreach (var line in lines)
        {
            _inputRecorder?.RecordStartCommand(line);
            _ = TryRunCommand(line, out _);
        }
    }

    // Only to the log file and the history, so that it's not in the way on a console
    private void LogCommand(LogLevel level, string message)
    {
        _logFile?.Write(level, CommandCategory, message);
        LogHistory.Add(level, CommandCategory, message);
    }
}
