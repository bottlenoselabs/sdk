// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The commands of an application, <see cref="Application.Commands" />: what the developer menu's console runs, what the application runs
///     after <c>--command</c> on its command line, and what tests send it. Each has a name and arguments after it, separated by spaces, with
///     double quotes around an argument that has spaces: <c>load "Models/Old crate.glb"</c>.
/// </summary>
/// <remarks>
///     <para>
///         Games declare theirs with <see cref="DeveloperCommandAttribute" /> and <see cref="GameCommandAttribute" />. Those of the application
///         are added when it runs; add those of other objects with <see cref="Add(ICommandProvider)" />. <c>help</c> is always there: it lists
///         the commands, and tells what one does.
///     </para>
/// </remarks>
[PublicAPI]
public sealed class Commands
{
    /// <summary>
    ///     The name of the feature switch of <see cref="IsEnabledDeveloperCommands" />, which the <c>IsEnabledDeveloperCommands</c> property of a
    ///     game's project sets.
    /// </summary>
    public const string IsEnabledDeveloperCommandsSwitch = "bottlenoselabs.DnaEngine.IsEnabledDeveloperCommands";

    private static readonly bool IsEnabledDeveloperCommandsValue =
        !AppContext.TryGetSwitch(IsEnabledDeveloperCommandsSwitch, out var isEnabled) || isEnabled;

    private readonly List<Command> _commands = [];
    private readonly Dictionary<string, Command> _commandsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Command>.AlternateLookup<ReadOnlySpan<char>> _commandsBySpan;
    private object? _owner;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Commands" /> class, with <c>help</c>.
    /// </summary>
    public Commands()
    {
        _commandsBySpan = _commandsByName.GetAlternateLookup<ReadOnlySpan<char>>();
        Add(new Command("help", "Lists the commands, or tells what one does", Help)
        {
            Parameters = [new CommandParameter("command", "string") { IsOptional = true }]
        });
    }

    /// <summary>
    ///     Gets a value indicating whether developer commands are added, those with <see cref="DeveloperCommandAttribute" />, and whether
    ///     there's a developer menu. They are in Debug builds of games, and in Release builds that have the development tools, such as for
    ///     play tests: those with the <c>IsEnabledImGui</c> property. The <c>IsEnabledDeveloperCommands</c> property of a game's project
    ///     chooses otherwise. NativeAOT and trimming leave them out of builds without them.
    /// </summary>
    [FeatureSwitchDefinition(IsEnabledDeveloperCommandsSwitch)]
    public static bool IsEnabledDeveloperCommands => IsEnabledDeveloperCommandsValue;

    /// <summary>
    ///     Gets the number of commands.
    /// </summary>
    public int Count => _commands.Count;

    /// <summary>
    ///     Gets a number that changes whenever a command is added or removed, so that what shows them knows when to look again.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    ///     Gets a command, in the order they were added.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <returns>The command.</returns>
    public Command this[int index] => _commands[index];

    /// <summary>
    ///     Gets an enumerator of the commands, in the order they were added, which makes no garbage.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public List<Command>.Enumerator GetEnumerator()
    {
        return _commands.GetEnumerator();
    }

    /// <summary>
    ///     Adds a command. A developer command isn't added to a build without them: see <see cref="IsEnabledDeveloperCommands" />.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <exception cref="InvalidOperationException">There's a command with the same name already.</exception>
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

    /// <summary>
    ///     Adds the commands of an object, such as those that it declares with <see cref="DeveloperCommandAttribute" /> and
    ///     <see cref="GameCommandAttribute" />. Remove them with <see cref="Remove(ICommandProvider)" /> when it's gone.
    /// </summary>
    /// <param name="provider">The object.</param>
    /// <exception cref="InvalidOperationException">There's a command with the same name as one of them already.</exception>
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

    /// <summary>
    ///     Removes a command.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns><c>true</c> if it was there; otherwise, <c>false</c>.</returns>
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

    /// <summary>
    ///     Removes the commands of an object, which <see cref="Add(ICommandProvider)" /> added.
    /// </summary>
    /// <param name="provider">The object.</param>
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

    /// <summary>
    ///     Finds a command by its name, in any case.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="command">The command, if there's one; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if there's one; otherwise, <c>false</c>.</returns>
    public bool TryGet(ReadOnlySpan<char> name, [NotNullWhen(true)] out Command? command)
    {
        return _commandsBySpan.TryGetValue(name, out command);
    }

    /// <summary>
    ///     Runs a line, as typed in the developer menu's console: a command's name, and its arguments after it. It isn't logged: see
    ///     <see cref="Application.TryRunCommand" /> for that.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="output">What the command says: its output if it ran, and why it didn't otherwise. Empty for a line without a command.</param>
    /// <returns><c>true</c> if a command ran; otherwise, <c>false</c>.</returns>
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

    /// <summary>
    ///     Runs a command. It isn't logged: see <see cref="Application.TryRunCommand" /> for that.
    /// </summary>
    /// <param name="name">The command's name, in any case.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="output">What the command says: its output if it ran, and why it didn't otherwise.</param>
    /// <returns><c>true</c> if it ran; otherwise, <c>false</c>, such as for a command that isn't there, or an argument that's wrong.</returns>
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

    /// <summary>
    ///     Splits a line into words: spaces separate them, and double quotes keep spaces in one, with <c>\"</c> for a quote in it and
    ///     <c>\\</c> for a backslash.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="words">The words, which this adds to.</param>
    /// <param name="error">Why it couldn't be split, or an empty string.</param>
    /// <returns><c>true</c> if it was split; otherwise, <c>false</c>, for a quote that isn't closed.</returns>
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

    /// <summary>
    ///     Puts an argument in quotes, if it needs them to be one word.
    /// </summary>
    /// <param name="argument">The argument.</param>
    /// <returns>The argument, as it's typed.</returns>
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
