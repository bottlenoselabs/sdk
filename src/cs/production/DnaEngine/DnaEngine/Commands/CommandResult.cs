// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct CommandResult
{
    private readonly string? _output;

    public CommandResult(string output)
    {
        _output = output;
    }

    public CommandResult(CommandProblem problem)
    {
        Problem = problem;
    }

    [MemberNotNullWhen(true, nameof(Problem))]
    public bool IsProblem => Problem != null;

    public string Output => _output ?? string.Empty;

    public CommandProblem? Problem { get; }

    public static implicit operator CommandResult(string output)
    {
        return new CommandResult(output);
    }

    public static implicit operator CommandResult(CommandProblem problem)
    {
        return new CommandResult(problem);
    }

    public static implicit operator CommandResult(Error error)
    {
        return new CommandResult(CommandProblem.Failed(error));
    }

    public static CommandResult FromString(string output)
    {
        return new CommandResult(output);
    }

    public static CommandResult FromCommandProblem(CommandProblem problem)
    {
        return new CommandResult(problem);
    }

    public static CommandResult FromError(Error error)
    {
        return new CommandResult(CommandProblem.Failed(error));
    }

    public override string ToString()
    {
        return IsProblem ? Problem.Message : Output;
    }
}
