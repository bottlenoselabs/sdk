// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct SlowDownSystem : ISystem
{
    public void Execute(
        ref Velocity velocity,
        in Drag drag,
        in FrameTime time)
    {
        var keptSpeed = MathF.Max(0, 1 - (drag.PerSecond * time.DeltaSeconds));
        velocity.Value *= keptSpeed;
    }
}
