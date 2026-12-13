// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobListBlock<T>(NativeHeap heap, int itemCount)
    where T : unmanaged
{
    private readonly NativeBlock _block = heap.Allocate<T>(itemCount);

    public Span<T> Items => _block.AsSpan<T>();

    public int Next { get; set; }

    public void Free(NativeHeap heap)
    {
        heap.Free(_block);
    }
}
