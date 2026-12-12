// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

[With<Idle>]
[Without<Wheel>]
internal partial struct CountIdleSystem : ISystem
{
    public Tally Tally;

    public void Execute(Entity entity)
    {
        Tally.Count++;
    }
}
