// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Outpost;

/// <summary>
///     What the player can change in the pause menu, for accessibility.
/// </summary>
internal sealed class Settings
{
    /// <summary>
    ///     Gets or sets a value indicating whether the screen shows how the player feels, such as red at its edges when they're hurt. Some
    ///     players find such effects hard to look at.
    /// </summary>
    public bool AreScreenEffectsOn { get; set; } = true;

    /// <summary>
    ///     Gets or sets a value indicating whether the HUD shows everything all the time, instead of only what changed. For players who
    ///     can't follow what fades in and out.
    /// </summary>
    public bool IsClassicHud { get; set; }
}
