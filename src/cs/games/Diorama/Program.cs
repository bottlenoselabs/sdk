// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Diorama: a 3D model from a C# script, for trying models, their hot reload, and the editor. Needs Blender. Cook the assets
// once, then run the game in Debug, and edit Assets/Raw/Models/Diorama.model.cs while it runs. The editor cooks it again:
//
//   dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Diorama
//   dotnet run --project src/cs/games/Diorama
//
// F1 shows and hides the editor, which needs the native ImGui library: run ext/build-imgui.sh once. Drag a window's title to dock it, or to take
// it out of the window. Drag next to the windows to turn the camera around the model, and scroll to zoom. Escape quits.
//
// To try another model, from anywhere: click Open... or drop a .glb file on the window, or start with --model <path>.
//
// With --screenshot <file.bmp>, saves one frame without the tools and quits, without showing a window; add --tools to have them in it. With
// --settings <file.ini>, saves where the tools' windows are in that file, and not with the user's settings. With --no-hot-reload, the editor
// doesn't cook, and the game keeps the assets it started with. It needs a GPU: Metal on macOS, Direct3D 12 or Vulkan on Windows, Vulkan on Linux.
using Diorama;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.SDL.ApplicationOptions
{
    LoggerFactory = loggerFactory,
    // Its garbage would be most of what the Performance window shows in Debug
    IsEnabledPoolLeakTracking = false
};
var screenshotPath = GetValue("--screenshot");
options.IsHidden |= screenshotPath != null;
if (args.Contains("--no-hot-reload"))
{
    options.IsEnabledAssetHotReload = false;
}

using var game = new Game(options, GetValue("--model") ?? "Models/Diorama.glb", screenshotPath, isShowingTools: screenshotPath == null || args.Contains("--tools"), GetValue("--settings"));
game.Run();
return game.ExitCode;

// What comes after an option, or null without it
string? GetValue(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}
