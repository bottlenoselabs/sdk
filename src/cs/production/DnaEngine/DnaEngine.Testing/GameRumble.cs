// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     How a gamepad rumbles, from <see cref="GameGamepad.GetRumble" />. Each strength is from 0 to 1.
/// </summary>
/// <param name="LowFrequency">The deep, heavy rumble.</param>
/// <param name="HighFrequency">The light, fast rumble.</param>
/// <param name="LeftTrigger">The left trigger's own rumble.</param>
/// <param name="RightTrigger">The right trigger's own rumble.</param>
[PublicAPI]
public readonly record struct GameRumble(
    float LowFrequency,
    float HighFrequency,
    float LeftTrigger,
    float RightTrigger);
