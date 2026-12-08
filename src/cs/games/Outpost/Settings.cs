// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Outpost;

/// <summary>
///     What the player can change in the pause menu, for accessibility. They're game commands too, in every build: also after
///     <c>--command</c>, such as <c>--command "screen-effects off"</c> for a player who can't look at them at all.
/// </summary>
internal sealed partial class Settings
{
    /// <summary>
    ///     Gets or sets a value indicating whether the screen shows how the player feels, such as red at its edges when they're hurt. Some
    ///     players find such effects hard to look at.
    /// </summary>
    [GameCommand("Whether the screen shows how the player feels, such as red at its edges when they're hurt", Name = "screen-effects")]
    public bool AreScreenEffectsOn { get; set; } = true;

    /// <summary>
    ///     Gets or sets a value indicating whether the HUD shows everything all the time, instead of only what changed. For players who
    ///     can't follow what fades in and out.
    /// </summary>
    [GameCommand("Whether the HUD shows everything all the time, instead of only what changed", Name = "classic-hud")]
    public bool IsClassicHud { get; set; }
}
