// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Outpost;

internal record struct Player(
    float Yaw,
    Vector2 WalkDirection,
    float TurnDirection)
{
    public const float WalkSpeed = 3;
    public const float TurnSpeed = 1.8f;
    public const float BodyRadius = 0.3f;
    public static readonly Vector3 StartPosition = new(0, 0, 4.2f);

    public readonly Vector3 Forward => new(MathF.Sin(Yaw), 0, -MathF.Cos(Yaw));

    public readonly Vector3 Right => new(MathF.Cos(Yaw), 0, MathF.Sin(Yaw));
}
