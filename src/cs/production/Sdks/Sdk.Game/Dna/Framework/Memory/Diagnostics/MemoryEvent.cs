// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Diagnostics;

[PublicAPI]
[StructLayout(LayoutKind.Sequential)]
public readonly struct MemoryEvent(
    long timestamp,
    long frame,
    long size,
    int allocatorId,
    int callSite,
    int threadIndex,
    MemoryEventKind kind) : IEquatable<MemoryEvent>
{
    public long Timestamp { get; } = timestamp;

    public long Frame { get; } = frame;

    public long Size { get; } = size;

    public int AllocatorId { get; } = allocatorId;

    public int CallSite { get; } = callSite;

    public int ThreadIndex { get; } = threadIndex;

    public MemoryEventKind Kind { get; } = kind;

    public static bool operator ==(in MemoryEvent left, in MemoryEvent right)
    {
        return left.IsEqualTo(in right);
    }

    public static bool operator !=(in MemoryEvent left, in MemoryEvent right)
    {
        return !left.IsEqualTo(in right);
    }

    public bool Equals(MemoryEvent other)
    {
        return IsEqualTo(in other);
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryEvent other && IsEqualTo(in other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Timestamp, Frame, Size, AllocatorId, CallSite, ThreadIndex, Kind);
    }

    private bool IsEqualTo(in MemoryEvent other)
    {
        return Timestamp == other.Timestamp
            && Frame == other.Frame
            && Size == other.Size
            && AllocatorId == other.AllocatorId
            && CallSite == other.CallSite
            && ThreadIndex == other.ThreadIndex
            && Kind == other.Kind;
    }
}
