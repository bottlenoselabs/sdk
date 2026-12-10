// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

[Without<ComputerPlayer>]
internal partial struct MovePaddlesSystem : ISystem
{
    public void Execute(
        ref Position position,
        in Paddle paddle,
        in Match match,
        in FrameTime time)
    {
        if (!match.IsOver)
        {
            Paddle.MoveBy(ref position, paddle.Direction * Paddle.Speed * time.DeltaSeconds);
        }
    }
}
