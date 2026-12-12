// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

internal partial struct LeavePlanetSystem : ISystem
{
    public Entity Planet;

    public void Execute(
        Entity entity,
        in Parent parent,
        WorldChanges changes)
    {
        if (parent.Value == Planet)
        {
            changes.RemoveParent(entity);
        }
    }
}
