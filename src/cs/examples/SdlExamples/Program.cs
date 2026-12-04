// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// SDL's official examples, with this repository's engine:
//
//   dotnet run --project src/cs/examples/SdlExamples
//
// Keys 1 and 2, or page up and page down, go to the previous and the next example, and Escape quits. Add the name of an example to start with
// it. What's after the name is for the example:
//
//   dotnet run --project src/cs/examples/SdlExamples -- Primitives
//   dotnet run --project src/cs/examples/SdlExamples -- InfiniteMonkeys --monkeys 1000
using Microsoft.Extensions.Logging;
using SdlExamples;

var firstExample = args.Length == 0 ? 0 : Game.FindExample(args[0]);
if (firstExample < 0)
{
    Console.Error.WriteLine($"There's no example {args[0]}. These are there: {string.Join(", ", Game.ExampleNames)}");
    return 1;
}

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.SDL.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options, firstExample, [.. args.Skip(1)]);
game.Run();
return game.ExitCode;
