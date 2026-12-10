// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct FadeSystem : ISystem
{
    public void Execute(
        Entity entity,
        ref Burst burst,
        in FrameTime time,
        WorldChanges changes)
    {
        burst.Age += time.DeltaSeconds;
        if (burst.Age >= burst.Duration)
        {
            changes.Destroy(entity);
        }
    }
}
