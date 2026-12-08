// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Does what a command does, with its arguments, whose number <see cref="Command.TryRun" /> has checked.
/// </summary>
/// <param name="arguments">The arguments: one for each parameter, without the optional ones at the end that weren't given.</param>
/// <returns>The output, or an empty string if there's none.</returns>
/// <exception cref="InvalidOperationException">The command can't be done now. Its message is the output.</exception>
/// <exception cref="ArgumentException">An argument is wrong. Its message is the output.</exception>
public delegate string CommandHandler(ReadOnlySpan<string> arguments);

/// <summary>
///     A command: a name, and what it does with the arguments after it. Games declare theirs with <see cref="DeveloperCommandAttribute" /> and
///     <see cref="GameCommandAttribute" />, which a source generator makes these of. See <see cref="Commands" />.
/// </summary>
[PublicAPI]
public sealed class Command
{
    private readonly CommandHandler _handler;
    private readonly ImmutableArray<CommandParameter> _parameters = [];
    private string? _usage;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Command" /> class.
    /// </summary>
    /// <param name="name">The name, which can't have spaces or quotes. Names are the same in any case.</param>
    /// <param name="description">What the command does, for its help.</param>
    /// <param name="handler">What the command does.</param>
    /// <exception cref="ArgumentException">The name is empty, or has a space or a quote.</exception>
    public Command(
        string name,
        string description,
        CommandHandler handler)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(handler);
        if (!IsValidName(name))
        {
            throw new ArgumentException($"A command's name can't be empty, or have spaces or quotes: '{name}'.", nameof(name));
        }

        Name = name;
        Description = description;
        _handler = handler;
    }

    /// <summary>
    ///     Gets the name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets what the command does.
    /// </summary>
    public string Description { get; }

    /// <summary>
    ///     Gets the page of the developer menu that the command is on, with a <c>/</c> between a page and a page in it, or <c>null</c> if it's
    ///     only in the console.
    /// </summary>
    public string? Menu { get; init; }

    /// <summary>
    ///     Gets a value indicating whether it's only for whoever makes the game, as <see cref="DeveloperCommandAttribute" /> makes it. Builds
    ///     without developer commands don't add it: see <see cref="Commands.IsEnabledDeveloperCommands" />.
    /// </summary>
    public bool IsDeveloper { get; init; }

    /// <summary>
    ///     Gets what the arguments are, in order. Only the last ones can be optional.
    /// </summary>
    /// <exception cref="ArgumentException">An optional parameter is before one that isn't.</exception>
    public ImmutableArray<CommandParameter> Parameters
    {
        get => _parameters;
        init
        {
            value = value.IsDefault ? [] : value;
            var requiredCount = 0;
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i].IsOptional)
                {
                    continue;
                }

                // One before it is optional
                if (requiredCount < i)
                {
                    throw new ArgumentException($"Only the last parameters of a command can be optional, and '{value[i].Name}' isn't.", nameof(value));
                }

                requiredCount++;
            }

            _parameters = value;
            RequiredParameterCount = requiredCount;
        }
    }

    /// <summary>
    ///     Gets the number of arguments that have to be given: the parameters that aren't optional.
    /// </summary>
    public int RequiredParameterCount { get; private init; }

    /// <summary>
    ///     Gets the variable, if the command is one, such as one of a property: then its name alone shows its value, and its name and a value
    ///     set it, unless it's read-only. Otherwise <c>null</c>.
    /// </summary>
    public CommandVariable? Variable { get; init; }

    /// <summary>
    ///     Gets how the command is written, such as <c>speed [factor]</c>, with a required argument between <c>&lt;</c> and <c>&gt;</c>, and an
    ///     optional one between <c>[</c> and <c>]</c>.
    /// </summary>
    public string Usage => _usage ??= CreateUsage();

    // The object whose commands it is: see Commands.Add(ICommandProvider)
    internal object? Owner { get; set; }

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="output">What the command says: its output if it ran, and why it didn't otherwise.</param>
    /// <returns><c>true</c> if it ran; otherwise, <c>false</c>, such as for an argument that's wrong.</returns>
    public bool TryRun(ReadOnlySpan<string> arguments, out string output)
    {
        if (arguments.Length < RequiredParameterCount || arguments.Length > _parameters.Length)
        {
            output = $"{Name} takes {DescribeArgumentCount()}: {Usage}";
            return false;
        }

        try
        {
            output = _handler(arguments) ?? string.Empty;
            return true;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or FormatException)
        {
            output = e.Message;
            return false;
        }
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return Usage;
    }

    // Not empty, and without what separates arguments
    internal static bool IsValidName(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return false;
        }

        foreach (var character in name)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character) || character is '"' or '\'')
            {
                return false;
            }
        }

        return true;
    }

    private string DescribeArgumentCount()
    {
        var count = _parameters.Length;
        if (count == 0)
        {
            return "no arguments";
        }

        if (RequiredParameterCount == count)
        {
            return count == 1 ? "1 argument" : $"{count} arguments";
        }

        return $"{RequiredParameterCount} to {count} arguments";
    }

    private string CreateUsage()
    {
        var usage = new StringBuilder(Name);
        foreach (var parameter in _parameters)
        {
            usage.Append(' ').Append(parameter.IsOptional ? '[' : '<').Append(parameter.Name).Append(parameter.IsOptional ? ']' : '>');
        }

        return usage.ToString();
    }
}
