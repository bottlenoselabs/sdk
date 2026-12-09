// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

[PublicAPI]
public readonly record struct GameRumble(
    float LowFrequency,
    float HighFrequency,
    float LeftTrigger,
    float RightTrigger);
