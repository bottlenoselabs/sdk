// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Paddles;

internal record struct Paddle(float Direction)
{
    public const float Width = 16;
    public const float Height = 104;
    public const float StartY = (Court.Height - Height) / 2;
    public const float Speed = 520;
    public const float ComputerSpeed = 380;

    public static void Reset(ref Position position)
    {
        position.Value = position.Value with { Y = StartY };
    }

    public static void MoveBy(ref Position position, float distance)
    {
        var y = Math.Clamp(position.Value.Y + distance, Court.WallThickness, Court.Height - Court.WallThickness - Height);
        position.Value = position.Value with { Y = y };
    }
}
