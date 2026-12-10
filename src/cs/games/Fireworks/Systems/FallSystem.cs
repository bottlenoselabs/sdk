// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct FallSystem : ISystem
{
    public void Execute(
        ref Velocity velocity,
        in Gravity gravity,
        in FrameTime time)
    {
        velocity.Value += gravity.Acceleration * time.DeltaSeconds;
    }
}
