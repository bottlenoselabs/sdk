// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using bottlenoselabs.DnaEngine;
using Microsoft.Extensions.Logging;

namespace Examples;

/// <summary>
///     Starts a game with the example that the command line says.
/// </summary>
internal static class ExampleProgram
{
    /// <summary>
    ///     Runs a game until it ends.
    /// </summary>
    /// <param name="arguments">The command line: the name of the first example, or its number if there are no categories, and what's for that example.</param>
    /// <param name="examples">All examples of the game.</param>
    /// <param name="createGame">Creates the game, with the index of the first example and the arguments that are for it.</param>
    /// <typeparam name="TGame">The game.</typeparam>
    /// <returns>The process's exit code.</returns>
    public static int Run<TGame>(
        ImmutableArray<string> arguments,
        ImmutableArray<ExampleInfo<TGame>> examples,
        Func<ApplicationOptions, int, ImmutableArray<string>, TGame> createGame)
        where TGame : ExampleGame<TGame>
    {
        var firstExample = arguments.IsEmpty ? 0 : FindExample(examples, arguments[0]);
        if (firstExample < 0)
        {
            Console.Error.WriteLine($"There's no example {arguments[0]}. These are there: {string.Join(", ", examples.Select(example => example.Title))}");
            return 1;
        }

        using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        using var options = new ApplicationOptions { LoggerFactory = loggerFactory };
        using var game = createGame(options, firstExample, [.. arguments.Skip(1)]);
        game.Run();
        return game.ExitCode;
    }

    // -1 if there's none
    private static int FindExample<TGame>(ImmutableArray<ExampleInfo<TGame>> examples, string nameOrNumber)
    {
        for (var i = 0; i < examples.Length; i++)
        {
            var example = examples[i];
            var isNumber = example.Category.Length == 0 && example.Number.ToString(CultureInfo.InvariantCulture) == nameOrNumber;
            if (isNumber || example.Name.Equals(nameOrNumber, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}
