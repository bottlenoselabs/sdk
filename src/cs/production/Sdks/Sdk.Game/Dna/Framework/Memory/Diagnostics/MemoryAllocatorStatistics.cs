// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public readonly struct MemoryAllocatorStatistics(
    int id,
    in StringName name,
    in StringName budget,
    long allocatedBytes,
    long peakBytes,
    long capacityBytes,
    long allocationCount,
    long freeCount,
    long resetCount,
    long liveCount) : IEquatable<MemoryAllocatorStatistics>
{
    public int Id { get; } = id;

    public StringName Name { get; } = name;

    public StringName Budget { get; } = budget;

    public long AllocatedBytes { get; } = allocatedBytes;

    public long PeakBytes { get; } = peakBytes;

    public long CapacityBytes { get; } = capacityBytes;

    public long AllocationCount { get; } = allocationCount;

    public long FreeCount { get; } = freeCount;

    public long ResetCount { get; } = resetCount;

    public long LiveCount { get; } = liveCount;

    public static bool operator ==(in MemoryAllocatorStatistics left, in MemoryAllocatorStatistics right)
    {
        return left.IsEqualTo(in right);
    }

    public static bool operator !=(in MemoryAllocatorStatistics left, in MemoryAllocatorStatistics right)
    {
        return !left.IsEqualTo(in right);
    }

    public bool Equals(MemoryAllocatorStatistics other)
    {
        return IsEqualTo(in other);
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryAllocatorStatistics other && IsEqualTo(in other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Id, Name, Budget, AllocatedBytes, PeakBytes, CapacityBytes, LiveCount);
    }

    private bool IsEqualTo(in MemoryAllocatorStatistics other)
    {
        return Id == other.Id
            && Name == other.Name
            && Budget == other.Budget
            && AllocatedBytes == other.AllocatedBytes
            && PeakBytes == other.PeakBytes
            && CapacityBytes == other.CapacityBytes
            && AllocationCount == other.AllocationCount
            && FreeCount == other.FreeCount
            && ResetCount == other.ResetCount
            && LiveCount == other.LiveCount;
    }
}
