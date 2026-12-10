// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Singleton]
public readonly record struct FrameTime
{
    public FrameTime(TimeSpan deltaTime)
    {
        DeltaTime = deltaTime;
        DeltaSeconds = (float)deltaTime.TotalSeconds;
    }

    public TimeSpan DeltaTime { get; }

    public float DeltaSeconds { get; }
}
