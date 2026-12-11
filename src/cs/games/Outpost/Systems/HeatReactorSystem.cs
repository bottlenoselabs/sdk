// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Outpost;

internal partial struct HeatReactorSystem : ISystem
{
    public void Execute(ref Reactor reactor, in FrameTime time)
    {
        reactor.Heat(time.DeltaSeconds);
    }
}
