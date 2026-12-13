// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Diagnostics;

[PublicAPI]
[StructLayout(LayoutKind.Sequential)]
public readonly record struct MemoryEvent(
    long Timestamp,
    long Frame,
    long Size,
    int AllocatorId,
    int CallSite,
    int ThreadIndex,
    MemoryEventKind Kind);
