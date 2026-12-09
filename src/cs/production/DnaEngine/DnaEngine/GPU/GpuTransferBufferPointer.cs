// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public readonly ref struct GpuTransferBufferPointer
{
    public readonly IntPtr Pointer;

    public readonly int ByteCount;

    internal GpuTransferBufferPointer(IntPtr pointer, int byteCount)
    {
        Pointer = pointer;
        ByteCount = byteCount;
    }

    public unsafe Span<TElement> AsSpan<TElement>(int offsetInBytes = 0, int elementCount = 0)
        where TElement : unmanaged
    {
        var sizeOfElement = sizeof(TElement);
        var spanPointer = (void*)(Pointer + offsetInBytes);
        if (elementCount == 0)
        {
            elementCount = (ByteCount - offsetInBytes) / sizeOfElement;
        }

        var span = new Span<TElement>(spanPointer, elementCount);
        return span;
    }
}
