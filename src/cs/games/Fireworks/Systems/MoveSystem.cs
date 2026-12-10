// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct MoveSystem : ISystem
{
    public void Execute(
        ref Position position,
        in Velocity velocity,
        in FrameTime time)
    {
        position.Value += velocity.Value * time.DeltaSeconds;
    }
}
