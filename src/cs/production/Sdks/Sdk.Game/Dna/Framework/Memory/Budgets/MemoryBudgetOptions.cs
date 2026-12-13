// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Budgets;

[PublicAPI]
public readonly struct MemoryBudgetOptions(
    in Name name,
    long size) : IEquatable<MemoryBudgetOptions>
{
    public Name Name { get; } = name;

    public long Size { get; } = size;

    public static bool operator ==(in MemoryBudgetOptions left, in MemoryBudgetOptions right)
    {
        return left.IsEqualTo(in right);
    }

    public static bool operator !=(in MemoryBudgetOptions left, in MemoryBudgetOptions right)
    {
        return !left.IsEqualTo(in right);
    }

    public bool Equals(MemoryBudgetOptions other)
    {
        return IsEqualTo(in other);
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryBudgetOptions other && IsEqualTo(in other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Name, Size);
    }

    private bool IsEqualTo(in MemoryBudgetOptions other)
    {
        return Name == other.Name
            && Size == other.Size;
    }
}
