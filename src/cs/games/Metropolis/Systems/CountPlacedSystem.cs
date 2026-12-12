// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

[Changed<WorldTransform3D>]
[With<Box>]
internal partial struct CountPlacedSystem : ISystem
{
    public Tally Tally;

    public void Execute(Entity entity)
    {
        Tally.Count++;
    }
}
