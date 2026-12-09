// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static class JobState
{
    public const int Free = 0;

    public const int Waiting = 1;

    public const int Queued = 2;

    public const int Running = 3;

    public const int Completing = 4;

    public const int Finished = 5;
}
