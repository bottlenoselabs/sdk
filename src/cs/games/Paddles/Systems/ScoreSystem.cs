// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

internal partial struct ScoreSystem : ISystem
{
    public void Execute(
        Entity entity,
        ref Position position,
        ref Velocity velocity,
        ref Ball ball,
        ref Match match,
        WorldChanges changes)
    {
        int direction;
        if (position.Value.X + Ball.Size < 0)
        {
            match.RightScore++;
            direction = -1;
        }
        else if (position.Value.X > Court.Width)
        {
            match.LeftScore++;
            direction = 1;
        }
        else
        {
            return;
        }

        ball.Reset(ref position, ref velocity);
        match.StartServe(direction);
        if (match.IsOver)
        {
            changes.Add<Hidden>(entity);
        }
    }
}
