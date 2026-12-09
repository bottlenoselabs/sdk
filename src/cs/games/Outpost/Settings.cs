// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Outpost;

internal sealed partial class Settings
{
    [GameCommand("Whether the screen shows how the player feels, such as red at its edges when they're hurt", Name = "screen-effects")]
    public bool AreScreenEffectsOn { get; set; } = true;

    [GameCommand("Whether the HUD shows everything all the time, instead of only what changed", Name = "classic-hud")]
    public bool IsClassicHud { get; set; }
}
