// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

[PublicAPI]
[AllowCopy]
public readonly struct MemoryStackMark(
    int allocatorId,
    long offset,
    bool isUpper) : IEquatable<MemoryStackMark>
{
    public int AllocatorId { get; } = allocatorId;

    public long Offset { get; } = offset;

    public bool IsUpper { get; } = isUpper;

    public static bool operator ==(MemoryStackMark left, MemoryStackMark right)
    {
        return left.IsEqualTo(right);
    }

    public static bool operator !=(MemoryStackMark left, MemoryStackMark right)
    {
        return !left.IsEqualTo(right);
    }

    public bool Equals(MemoryStackMark other)
    {
        return IsEqualTo(other);
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryStackMark other && IsEqualTo(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(AllocatorId, Offset, IsUpper);
    }

    private bool IsEqualTo(MemoryStackMark other)
    {
        return AllocatorId == other.AllocatorId
            && Offset == other.Offset
            && IsUpper == other.IsUpper;
    }
}
