// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

[With<Box>]
[Without<Parent>]
internal partial struct JoinPlanetSystem : ISystem
{
    public Entity Planet;

    public void Execute(Entity entity, WorldChanges changes)
    {
        changes.SetParent(entity, Planet);
    }
}
