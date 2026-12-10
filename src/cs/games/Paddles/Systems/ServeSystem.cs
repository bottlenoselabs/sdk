// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Paddles;

internal partial struct ServeSystem : ISystem
{
    public void Execute(
        ref Velocity velocity,
        in Ball ball,
        ref Match match,
        in FrameTime time)
    {
        if (match.IsOver || velocity.Value != Vector2.Zero)
        {
            return;
        }

        match.ServeCountdown -= time.DeltaTime;
        if (match.ServeCountdown <= TimeSpan.Zero)
        {
            velocity.Value = ball.GetServeVelocity(match.ServeDirection, match.ServeNumber++);
        }
    }
}
