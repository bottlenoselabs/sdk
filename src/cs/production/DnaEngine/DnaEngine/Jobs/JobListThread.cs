// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[StructLayout(LayoutKind.Explicit, Size = 256)]
internal struct JobListThread
{
    [FieldOffset(0)]
    public int Block;

    [FieldOffset(4)]
    public int BlockCount;

    [FieldOffset(8)]
    public int Count;

    [FieldOffset(12)]
    public int BatchBlock;

    [FieldOffset(16)]
    public int BatchStart;

    [FieldOffset(20)]
    public int BatchCount;

    [FieldOffset(24)]
    public bool HasBlock;

    [FieldOffset(25)]
    public bool IsInBatch;
}
