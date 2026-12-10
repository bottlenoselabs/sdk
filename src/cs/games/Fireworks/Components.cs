// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal record struct Position(Vector2 Value);

internal record struct Velocity(Vector2 Value);

internal readonly record struct Drag(float PerSecond);

internal record struct Launcher(
    float X,
    float Countdown,
    int VolleyLeft,
    RandomNumbers RandomNumbers);

internal record struct Burst(
    Vector3 Color,
    float Age,
    float Duration);

[Singleton]
internal readonly record struct Gravity(Vector2 Acceleration);
