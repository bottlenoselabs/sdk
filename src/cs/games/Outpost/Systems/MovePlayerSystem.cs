// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Outpost;

internal partial struct MovePlayerSystem : ISystem
{
    public void Execute(
        ref Transform3D transform,
        ref Player player,
        in FrameTime time)
    {
        player.Yaw += player.TurnDirection * Player.TurnSpeed * time.DeltaSeconds;
        var position = transform.Matrix.Translation;
        if (player.WalkDirection != Vector2.Zero)
        {
            var walkDirection = (player.Right * player.WalkDirection.X) + (player.Forward * player.WalkDirection.Y);
            var step = Vector3.Normalize(walkDirection) * Player.WalkSpeed * time.DeltaSeconds;
            var floorPosition = Room.PushOutOfObstacles(new Vector2(position.X + step.X, position.Z + step.Z), Player.BodyRadius);
            position = new Vector3(floorPosition.X, 0, floorPosition.Y);
        }

        transform = new Transform3D(Matrix4x4.CreateRotationY(-player.Yaw) * Matrix4x4.CreateTranslation(position));
    }
}
