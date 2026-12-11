// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Outpost;

internal partial struct TiltHeadSystem : ISystem
{
    public void Execute(ref Transform3D transform, in Head head)
    {
        transform = new Transform3D(Matrix4x4.CreateRotationX(head.Pitch) * Matrix4x4.CreateTranslation(0, Head.Height, 0));
    }
}
