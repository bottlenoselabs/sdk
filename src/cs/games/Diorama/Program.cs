// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Diorama;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions
{
    LoggerFactory = loggerFactory
};
var screenshotPath = GetValue("--screenshot");
options.IsHidden |= screenshotPath != null;
if (args.Contains("--no-hot-reload"))
{
    options.IsEnabledAssetHotReload = false;
}

using var game = new Game(options, GetValue("--model") ?? "Models/Diorama.glb", screenshotPath, isShowingTools: screenshotPath == null || args.Contains("--tools"), GetValue("--settings"));
return game.Run().IsError ? 1 : game.ExitCode;

string? GetValue(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}
