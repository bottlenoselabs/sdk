// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// SDL's official examples, with this repository's engine:
//
//   dotnet run --project src/cs/examples/SDL
//
// Keys 1 and 2, or page up and page down, go to the previous and the next example, and Escape quits. Add the name of an example to start with
// it. What's after the name is for the example:
//
//   dotnet run --project src/cs/examples/SDL -- Primitives
//   dotnet run --project src/cs/examples/SDL -- InfiniteMonkeys --monkeys 1000
using Examples;
using Examples.SDL;

return ExampleProgram.Run([.. args], Game.AllExamples, (options, firstExample, arguments) => new Game(options, firstExample, arguments));
