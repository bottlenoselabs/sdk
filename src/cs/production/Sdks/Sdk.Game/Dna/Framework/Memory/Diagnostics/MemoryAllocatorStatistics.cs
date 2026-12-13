// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Diagnostics;

[PublicAPI]
public readonly record struct MemoryAllocatorStatistics(
    int Id,
    MemoryAllocatorKind Kind,
    Name Name,
    Name Budget,
    long AllocatedBytes,
    long PeakBytes,
    long CommittedBytes,
    long AllocationCount,
    long FreeCount,
    long ResetCount,
    long LiveCount);
