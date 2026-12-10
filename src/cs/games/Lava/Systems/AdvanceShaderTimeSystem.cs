// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Lava;

internal partial struct AdvanceShaderTimeSystem : ISystem
{
    public void Execute(ref ShaderTime shaderTime, in FrameTime frameTime)
    {
        shaderTime.Value += frameTime.DeltaTime;
    }
}
