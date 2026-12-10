// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine;

public delegate CommandResult CommandHandler(ReadOnlySpan<string> arguments);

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
        if (Checks.IsEnabled && !IsValidName(name))
        {
            Checks.Fail($"A command's name isn't empty, and has no spaces or quotes, unlike '{name}'.");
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

                if (Checks.IsEnabled && requiredCount < i)
                {
                    Checks.Fail($"Only the last parameters of a command can be optional, and '{value[i].Name}' comes after one that is.");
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

    public CommandResult Run(ReadOnlySpan<string> arguments)
    {
        if (arguments.Length < RequiredParameterCount || arguments.Length > _parameters.Length)
        {
            return new CommandProblem(CommandProblemKind.WrongArgumentCount, $"{Name} takes {DescribeArgumentCount()}: {Usage}")
            {
                Command = Name,
                Usage = Usage
            };
        }

        var result = _handler(arguments);
        if (!result.IsProblem)
        {
            return result;
        }

        var problem = result.Problem;
        return problem with
        {
            Command = problem.Command ?? Name,
            Usage = problem.Usage ?? Usage
        };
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
