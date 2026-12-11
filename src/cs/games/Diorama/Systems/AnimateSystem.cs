// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace Diorama;

internal partial struct AnimateSystem : ISystem
{
    public void Execute(
        ref Animator animator,
        in GpuModelPose pose,
        in FrameTime time)
    {
        animator.Time += time.DeltaTime * animator.Speed;
        pose.SetAnimation(animator.Animation, animator.Time);
    }
}
