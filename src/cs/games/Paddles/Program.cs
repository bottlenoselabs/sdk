// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Paddles: two paddles and a ball, for trying out the SDK and SDL. Left: W and S. Right: the arrow keys, or the computer until
// someone presses one. Space serves, Escape quits.
//
// `--frames <count>` quits after that many frames, with the computer playing both sides and 1/60 of a second per frame: for checking
// that the game runs, for example in CI with SDL_VIDEODRIVER=dummy. It prints the score. `--screenshot <file.bmp>` also saves
// the last frame.
using System.Globalization;
using Microsoft.Extensions.Logging;
using Paddles;

var frames = ArgumentValue("--frames");
int? frameCount = frames == null ? null : int.Parse(frames, CultureInfo.InvariantCulture);
var screenshotFilePath = ArgumentValue("--screenshot");

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options, frameCount, screenshotFilePath);
game.Run();

string? ArgumentValue(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}
