// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using Microsoft.Extensions.Logging;
using Paddles;

var frames = ArgumentValue("--frames");
int? frameCount = frames == null ? null : int.Parse(frames, CultureInfo.InvariantCulture);
var screenshotFilePath = ArgumentValue("--screenshot");

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options, frameCount, screenshotFilePath);
return game.Run().IsError ? 1 : 0;

string? ArgumentValue(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}
