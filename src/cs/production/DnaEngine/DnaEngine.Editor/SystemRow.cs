// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Editor;

internal readonly record struct SystemRow(
    string Name,
    string ShortName,
    float ExecuteMilliseconds,
    float ApplyMilliseconds,
    int ChunkCount,
    int FramesSinceRun)
{
    public const int FramesListedAfterRun = 120;

    public bool IsListed => FramesSinceRun < FramesListedAfterRun;
}
