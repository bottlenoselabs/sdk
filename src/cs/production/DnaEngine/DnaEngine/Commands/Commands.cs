// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class Commands
{
    public const string IsEnabledDeveloperCommandsSwitch = "bottlenoselabs.DnaEngine.IsEnabledDeveloperCommands";

    private static readonly bool IsEnabledDeveloperCommandsValue =
        !AppContext.TryGetSwitch(IsEnabledDeveloperCommandsSwitch, out var isEnabled) || isEnabled;

    private readonly List<Command> _commands = [];
    private readonly Dictionary<string, Command> _commandsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Command>.AlternateLookup<ReadOnlySpan<char>> _commandsBySpan;
    private object? _owner;

    public Commands()
    {
        _commandsBySpan = _commandsByName.GetAlternateLookup<ReadOnlySpan<char>>();
        Add(new Command("help", "Lists the commands, or tells what one does", Help)
        {
            Parameters = [new CommandParameter("command", "string") { IsOptional = true }]
        });
    }

    [FeatureSwitchDefinition(IsEnabledDeveloperCommandsSwitch)]
    public static bool IsEnabledDeveloperCommands => IsEnabledDeveloperCommandsValue;

    public int Count => _commands.Count;

    public int Version { get; private set; }

    public Command this[int index] => _commands[index];

    public List<Command>.Enumerator GetEnumerator()
    {
        return _commands.GetEnumerator();
    }

    public void Add(Command command)
    {
        if (command.IsDeveloper && !IsEnabledDeveloperCommands)
        {
            return;
        }

        if (!_commandsByName.TryAdd(command.Name, command))
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"Commands.Add adds a command with a name of its own, and there's a command named '{command.Name}' already.");
            }

            return;
        }

        command.Owner = _owner;
        _commands.Add(command);
        Version++;
    }

    public void Add(ICommandProvider provider)
    {
        var previousOwner = _owner;
        _owner = provider;
        try
        {
            provider.AddCommands(this);
        }
        finally
        {
            _owner = previousOwner;
        }
    }

    public bool Remove(Command command)
    {
        if (!_commandsByName.TryGetValue(command.Name, out var added) || added != command)
        {
            return false;
        }

        _commandsByName.Remove(command.Name);
        _commands.Remove(command);
        Version++;
        return true;
    }

    public void Remove(ICommandProvider provider)
    {
        for (var i = _commands.Count - 1; i >= 0; i--)
        {
            if (_commands[i].Owner == provider)
            {
                Remove(_commands[i]);
            }
        }
    }

    public bool TryGet(ReadOnlySpan<char> name, [NotNullWhen(true)] out Command? command)
    {
        return _commandsBySpan.TryGetValue(name, out command);
    }

    public CommandResult Run(ReadOnlySpan<char> line)
    {
        var words = new List<string>();
        if (!TrySplit(line, words))
        {
            return new CommandProblem(CommandProblemKind.QuoteNotClosed, "A quote isn't closed.");
        }

        if (words.Count == 0)
        {
            return new CommandProblem(CommandProblemKind.NoCommand, "There's no command to run.");
        }

        return Run(words[0], CollectionsMarshal.AsSpan(words)[1..]);
    }

    public CommandResult Run(
        string name,
        ReadOnlySpan<string> arguments)
    {
        if (!TryGet(name, out var command))
        {
            return new CommandProblem(CommandProblemKind.UnknownCommand, $"There's no command named '{name}'. Type help to see them.")
            {
                Command = name
            };
        }

        return command.Run(arguments);
    }

    internal static bool TrySplit(
        ReadOnlySpan<char> line,
        List<string> words)
    {
        var word = new StringBuilder();
        var isInWord = false;
        var isQuoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];
            if (isQuoted)
            {
                if (character == '\\' && i + 1 < line.Length && line[i + 1] is '"' or '\\')
                {
                    word.Append(line[++i]);
                }
                else if (character == '"')
                {
                    isQuoted = false;
                }
                else
                {
                    word.Append(character);
                }
            }
            else if (char.IsWhiteSpace(character))
            {
                if (isInWord)
                {
                    words.Add(word.ToString());
                    word.Clear();
                    isInWord = false;
                }
            }
            else
            {
                isInWord = true;
                if (character == '"')
                {
                    isQuoted = true;
                }
                else
                {
                    word.Append(character);
                }
            }
        }

        if (isQuoted)
        {
            return false;
        }

        if (isInWord)
        {
            words.Add(word.ToString());
        }

        return true;
    }

    internal static string Quote(string argument)
    {
        var isPlain = argument.Length > 0;
        foreach (var character in argument)
        {
            isPlain &= !char.IsWhiteSpace(character) && character is not ('"' or '\\');
        }

        return isPlain ? argument : $"\"{argument.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
    }

    private CommandResult Help(ReadOnlySpan<string> arguments)
    {
        if (arguments.Length == 0)
        {
            var list = new StringBuilder("Commands:");
            foreach (var command in _commands.OrderBy(static command => command.Name, StringComparer.OrdinalIgnoreCase))
            {
                list.Append("\n  ").Append(command.Usage).Append(" - ").Append(command.Description);
            }

            return list.ToString();
        }

        if (!TryGet(arguments[0], out var described))
        {
            return new CommandProblem(CommandProblemKind.UnknownCommand, $"There's no command named '{arguments[0]}'.")
            {
                Parameter = "command",
                Argument = arguments[0]
            };
        }

        var help = new StringBuilder(described.Usage).Append(" - ").Append(described.Description);
        foreach (var parameter in described.Parameters)
        {
            help.Append("\n  ").Append(parameter.Name).Append(": ").Append(parameter.Type);
            if (parameter.Choices.Length > 0)
            {
                help.Append(" (").AppendJoin(", ", parameter.Choices).Append(')');
            }

            if (parameter.IsOptional)
            {
                help.Append(parameter.DefaultValue == null ? ", optional" : $", {parameter.DefaultValue} if it's left out");
            }
        }

        AppendVariable(help, described.Variable);
        return help.ToString();
    }

    private static void AppendVariable(StringBuilder help, CommandVariable? variable)
    {
        if (variable == null)
        {
            return;
        }

        if (!double.IsNaN(variable.Minimum) || !double.IsNaN(variable.Maximum))
        {
            help.Append("\n  From ")
                .Append(double.IsNaN(variable.Minimum) ? "any" : variable.Minimum.ToString(CultureInfo.InvariantCulture))
                .Append(" to ")
                .Append(double.IsNaN(variable.Maximum) ? "any" : variable.Maximum.ToString(CultureInfo.InvariantCulture));
        }

        Span<char> value = stackalloc char[256];
        var isComplete = variable.TryFormat(value, out var length);
        help.Append("\n  It's ").Append(value[..length]).Append(isComplete ? string.Empty : "...");
        if (variable.IsReadOnly)
        {
            help.Append(", and it can only be read");
        }
    }
}
