// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Diorama: a 3D model from a C# script, lit and turning, for trying models and their hot reload. Needs Blender. Cook the assets and
// keep cooking them as you save, then run the game in Debug, and edit Assets/Raw/Models/Diorama.model.cs while it runs:
//
//   dotnet run --project src/cs/production/Assetyard -- watch src/cs/games/Diorama
//   dotnet run --project src/cs/games/Diorama
//
// F1 shows and hides the tools, which need the native ImGui library: run ext/build-imgui.sh once. Drag a tool's title to dock it, or to take
// it out of the window. Escape quits. With --screenshot <file.bmp>, saves one frame without the tools and quits; add --tools to have them in
// it. It needs a GPU: Metal on macOS, Direct3D 12 or Vulkan on Windows, Vulkan on Linux.
using Diorama;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.SDL.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options, args is ["--screenshot", var path, ..] ? path : null, args is [] or [.., "--tools"]);
game.Run();
return game.ExitCode;
