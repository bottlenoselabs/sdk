// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class MacOSCrashReport
{
    public required string Path { get; init; }

    public required string Crash { get; init; }

    public required bool IsOfEarlierCrash { get; init; }
}
