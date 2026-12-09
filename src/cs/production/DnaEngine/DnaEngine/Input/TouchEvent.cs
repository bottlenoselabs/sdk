// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct TouchEvent
{
    public readonly Window Window;

    public readonly long FingerId;

    public readonly Vector2 Position;

    public readonly Vector2 PositionDelta;

    public readonly float Pressure;

    public readonly bool IsCanceled;

    internal TouchEvent(
        Window window,
        long fingerId,
        Vector2 position,
        Vector2 positionDelta,
        float pressure,
        bool isCanceled)
    {
        Window = window;
        FingerId = fingerId;
        Position = position;
        PositionDelta = positionDelta;
        Pressure = pressure;
        IsCanceled = isCanceled;
    }
}
