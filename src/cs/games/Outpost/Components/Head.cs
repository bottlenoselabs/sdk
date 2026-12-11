// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Outpost;

internal record struct Head(float Pitch)
{
    public const float Height = 1.7f;
    public const float StartPitch = -0.15f;
    private const float MaximumPitch = 1.4f;

    public void Tilt(float turn)
    {
        Pitch = Math.Clamp(Pitch - turn, -MaximumPitch, MaximumPitch);
    }
}
