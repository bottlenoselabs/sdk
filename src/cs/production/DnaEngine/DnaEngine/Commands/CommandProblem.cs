// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed record CommandProblem
{
    public CommandProblem(CommandProblemKind kind, string message)
    {
        Kind = kind;
        Message = message;
    }

    public CommandProblemKind Kind { get; }

    public string Message { get; }

    public string? Command { get; init; }

    public string? Parameter { get; init; }

    public string? Argument { get; init; }

    public string? Usage { get; init; }

    public Error? Error { get; init; }

    public static CommandProblem NotPossible(string message)
    {
        return new CommandProblem(CommandProblemKind.NotPossible, message);
    }

    public static CommandProblem ArgumentOutOfRange(string parameter, string message)
    {
        return new CommandProblem(CommandProblemKind.ArgumentOutOfRange, message) { Parameter = parameter };
    }

    public static CommandProblem Failed(Error error)
    {
        return new CommandProblem(CommandProblemKind.Failed, error.Message) { Error = error };
    }

    public static CommandProblem FromArgument(
        Error error,
        string parameter,
        string argument)
    {
        var kind = error.Code == ErrorCode.OutOfRange ? CommandProblemKind.ArgumentOutOfRange : CommandProblemKind.ArgumentNotParsed;
        return new CommandProblem(kind, error.Message) { Parameter = parameter, Argument = argument, Error = error };
    }

    public override string ToString()
    {
        return Message;
    }
}
