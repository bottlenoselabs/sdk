// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Outpost: a room of a science fiction outpost, with each of the four types of game UI that bottlenoselabs.DnaEngine.UI draws, as Erik
// Fagerholt and Magnus Lorentzon named them in "Beyond the HUD" (2009): whether the player's character knows of it, and whether it's
// in the world or on the screen.
//
// - Diegetic, part of the world, and the character knows of it: the terminal's screen, whose button vents the reactor, within reach;
//   look at it and click, or click it with Left Alt's pointer. And the inventory and the skills, a hologram that the character's suit
//   shows, as in Dead Space: Tab, or a gamepad's north button, opens and closes it, and the world goes on meanwhile. The mouse still
//   looks around, and the hologram stays where it is until the player turns away from it; the arrow keys move between its buttons, and
//   Q and E, or the shoulder buttons, switch its tabs.
// - Non-diegetic, on the screen, only for the player: the HUD, which shows health and the objective when they change, and the pause
//   menu, which stops the game.
// - Spatial, in the world, only for the player: the marker over the reactor's door, which fades out near it, its ring on the floor,
//   and the crate's label.
// - Meta, on the screen, and the character feels it: the screen's edges flash red when they're hurt, and pulse while their health is
//   low. The reactor hurts them once it's past 1100 K.
//
// The pause menu turns the screen effects off, or the HUD to a classic one that shows everything all the time: the article "Diegetic
// and Non-Diegetic UI in Games" by Nasty Rodent says why each type needs such settings.
//
// W, A, S and D walk, and Q and E turn. The mouse, or a gamepad's right stick, looks around, and a click presses the button in the
// middle of the screen, such as the terminal's. Left Alt shows a pointer instead, to click anywhere, until it's pressed again, and the
// pause menu has one too. The arrow keys or a gamepad move the focus between buttons, and Enter, Space or the gamepad's
// south button presses one. Escape, or the gamepad's east button, goes back, or pauses. It needs a GPU: Metal on macOS, Direct3D 12 or
// Vulkan on Windows, Vulkan on Linux.
//
// The font is KenVector Future by Kenney (www.kenney.nl), under CC0.
using Microsoft.Extensions.Logging;
using Outpost;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options);
game.Run();
return game.ExitCode;
