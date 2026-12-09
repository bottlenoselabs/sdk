// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine;

public delegate string CommandHandler(ReadOnlySpan<string> arguments);

[PublicAPI]
public sealed class Command
{
    private readonly CommandHandler _handler;
    private readonly ImmutableArray<CommandParameter> _parameters = [];
    private string? _usage;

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

    public string Name { get; }

    public string Description { get; }

    public string? Menu { get; init; }

    public bool IsDeveloper { get; init; }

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

    public int RequiredParameterCount { get; private init; }

    public CommandVariable? Variable { get; init; }

    public string Usage => _usage ??= CreateUsage();

    internal object? Owner { get; set; }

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

    public override string ToString()
    {
        return Usage;
    }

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
