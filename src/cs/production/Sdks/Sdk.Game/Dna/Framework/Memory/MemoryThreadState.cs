// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory;

internal unsafe struct MemoryThreadState
{
    public int Index;
    public int ManagedThreadId;
    public int SingleFrameStackId;
    public int EvenFrameStackId;
    public int OddFrameStackId;
    public long EventCount;
    public nint Events;
}
