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
        ArgumentNullException.ThrowIfNull(command);
        if (command.IsDeveloper && !IsEnabledDeveloperCommands)
        {
            return;
        }

        if (!_commandsByName.TryAdd(command.Name, command))
        {
            throw new InvalidOperationException($"There's a command named '{command.Name}' already.");
        }

        command.Owner = _owner;
        _commands.Add(command);
        Version++;
    }

    public void Add(ICommandProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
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
        ArgumentNullException.ThrowIfNull(command);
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
        ArgumentNullException.ThrowIfNull(provider);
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

    public bool TryRun(ReadOnlySpan<char> line, out string output)
    {
        var words = new List<string>();
        if (!TrySplit(line, words, out var error))
        {
            output = error;
            return false;
        }

        if (words.Count == 0)
        {
            output = string.Empty;
            return false;
        }

        return TryRun(words[0], CollectionsMarshal.AsSpan(words)[1..], out output);
    }

    public bool TryRun(
        string name,
        ReadOnlySpan<string> arguments,
        out string output)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!TryGet(name, out var command))
        {
            output = $"There's no command named '{name}'. Type help to see them.";
            return false;
        }

        return command.TryRun(arguments, out output);
    }

    internal static bool TrySplit(
        ReadOnlySpan<char> line,
        List<string> words,
        out string error)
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
            error = "A quote isn't closed.";
            return false;
        }

        if (isInWord)
        {
            words.Add(word.ToString());
        }

        error = string.Empty;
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

    private string Help(ReadOnlySpan<string> arguments)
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
            throw new ArgumentException($"There's no command named '{arguments[0]}'.");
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
