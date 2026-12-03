// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Arguments: how to draw ("renderer", "surface" or "gpu"), and optionally "fail" to fail while starting
using bottlenoselabs.SDL.Testing.Tests.Game;

using var game = new TestGame(args[0], isFailing: args is [_, "fail"]);
game.Run();
return game.ExitCode;
