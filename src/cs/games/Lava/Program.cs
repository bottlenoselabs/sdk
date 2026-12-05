// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Lava: a shader that fills the window, for trying hot reload. Cook the shaders and keep cooking them as you save, then run the
// game in Debug, and edit Assets/Raw/Shaders/ while it runs:
//
//   dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- watch src/cs/games/Lava
//   dotnet run --project src/cs/games/Lava
//
// Escape quits. It needs a GPU: Metal on macOS, Direct3D 12 or Vulkan on Windows, Vulkan on Linux.
using Lava;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options);
game.Run();
return game.ExitCode;
