// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public struct MemoryOptions : IEquatable<MemoryOptions>
{
    public const long Megabyte = 1024 * 1024;

    public const int MaximumBudgetCount = MemoryOptionsBudgets.MaximumCount;

    private MemoryOptionsBudgets _budgets;
    private int _budgetCount;

    public MemoryOptions()
    {
    }

    public long? Size { get; set; }

    public long MinimumSize { get; set; } = 64 * Megabyte;

    public long EngineBudget { get; set; } = 64 * Megabyte;

    public long EntitiesBudget { get; set; } = 256 * Megabyte;

    public long JobsBudget { get; set; } = 64 * Megabyte;

    public long FramesBudget { get; set; } = 64 * Megabyte;

    public long GpuBudget { get; set; } = 1024 * Megabyte;

    public long FrameSizePerThread { get; set; } = Megabyte;

    [UnscopedRef]
    public readonly ReadOnlySpan<MemoryBudgetOptions> Budgets => ((ReadOnlySpan<MemoryBudgetOptions>)_budgets)[.._budgetCount];

    public int EventsPerThread { get; set; } = 4096;

    public bool? IsRecordingEvents { get; set; }

    public void AddBudget(
        in StringName name,
        long size)
    {
        if (_budgetCount == MaximumBudgetCount)
        {
            Checks.Fail("A game has at most {0} memory budgets of its own, and '{1}' would be one more."u8, MaximumBudgetCount, name);
            return;
        }

        _budgets[_budgetCount++] = new MemoryBudgetOptions(in name, size);
    }

    public static bool operator ==(in MemoryOptions left, in MemoryOptions right)
    {
        return left.IsEqualTo(in right);
    }

    public static bool operator !=(in MemoryOptions left, in MemoryOptions right)
    {
        return !left.IsEqualTo(in right);
    }

    public readonly bool Equals(MemoryOptions other)
    {
        return IsEqualTo(in other);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is MemoryOptions other && IsEqualTo(in other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Size, MinimumSize, EngineBudget, EntitiesBudget, JobsBudget, FramesBudget, GpuBudget, _budgetCount);
    }

    private readonly bool IsEqualTo(in MemoryOptions other)
    {
        return Size == other.Size
            && MinimumSize == other.MinimumSize
            && EngineBudget == other.EngineBudget
            && EntitiesBudget == other.EntitiesBudget
            && JobsBudget == other.JobsBudget
            && FramesBudget == other.FramesBudget
            && GpuBudget == other.GpuBudget
            && FrameSizePerThread == other.FrameSizePerThread
            && EventsPerThread == other.EventsPerThread
            && IsRecordingEvents == other.IsRecordingEvents
            && Budgets.SequenceEqual(other.Budgets);
    }
}
