// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct StartFinaleSystem : ISystem
{
    private const int RocketsEach = 4;

    public void Execute(ref Launcher launcher)
    {
        launcher.VolleyLeft += RocketsEach - 1;
        launcher.Countdown = 0;
    }
}
