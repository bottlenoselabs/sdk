// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Small examples of SDL's GPU API, from a triangle to compute shaders. Cook their shaders once, then run them:
//
//   dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/examples/SDL.Gpu
//   dotnet run --project src/cs/examples/SDL.Gpu
//
// Keys 1 and 2, or page up and page down, go to the previous and the next example, and Escape quits. Add the name or the number of an example to start with it:
//
//   dotnet run --project src/cs/examples/SDL.Gpu -- BasicTriangle
using Examples;
using Examples.SDL.Gpu;

return ExampleProgram.Run([.. args], Game.AllExamples, (options, firstExample, arguments) => new Game(options, firstExample, arguments));
