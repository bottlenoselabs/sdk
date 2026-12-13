// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Diagnostics;

internal static class MemoryKindNames
{
    public static ReadOnlySpan<byte> Get(NativeAllocatorKind kind)
    {
        return kind switch
        {
            NativeAllocatorKind.Stack => "Stack"u8,
            NativeAllocatorKind.Pool => "Pool"u8,
            NativeAllocatorKind.Heap => "Heap"u8,
            NativeAllocatorKind.Frame => "Frame"u8,
            _ => "None"u8
        };
    }

    public static ReadOnlySpan<byte> Get(MemoryEventKind kind)
    {
        return kind switch
        {
            MemoryEventKind.Allocate => "Allocate"u8,
            MemoryEventKind.Free => "Free"u8,
            MemoryEventKind.Reset => "Reset"u8,
            _ => "None"u8
        };
    }
}
