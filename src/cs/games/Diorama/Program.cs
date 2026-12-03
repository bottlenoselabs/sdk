// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Diorama: a 3D model from a C# script, lit and turning, for trying models, their hot reload, and the editor. Needs Blender. Cook the assets
// once, then run the game in Debug, and edit Assets/Raw/Models/Diorama.model.cs while it runs. The editor cooks it again:
//
//   dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Diorama
//   dotnet run --project src/cs/games/Diorama
//
// F1 shows and hides the editor, which needs the native ImGui library: run ext/build-imgui.sh once. Drag a window's title to dock it, or to take
// it out of the window. Escape quits. With --screenshot <file.bmp>, saves one frame without the tools and quits, without showing a window; add
// --tools to have them in it. With --no-hot-reload, the editor doesn't cook, and the game keeps the assets it started with. It needs a GPU: Metal on macOS, Direct3D 12 or Vulkan on Windows, Vulkan on Linux.
using Diorama;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.SDL.ApplicationOptions { LoggerFactory = loggerFactory };
var screenshotPath = args is ["--screenshot", var path, ..] ? path : null;
options.IsHidden |= screenshotPath != null;
if (args.Contains("--no-hot-reload"))
{
    options.IsEnabledAssetHotReload = false;
}

using var game = new Game(options, screenshotPath, isShowingTools: screenshotPath == null || args.Contains("--tools"));
game.Run();
return game.ExitCode;
