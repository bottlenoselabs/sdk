// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.Tests;

namespace bottlenoselabs.DnaEngine.Editor.Tests;

[Collection(nameof(MemoryHistoryTests))]
[CollectionDefinition(nameof(MemoryHistoryTests), DisableParallelization = true)]
public sealed class MemoryHistoryTests
{
    private const int MeasurementCount = 20;
    private const int UpdatesPerMeasurement = 200;

    [Fact]
    public void MeasuringMakesNoGarbage()
    {
        using var memory = TestMemory.Use(new MemoryOptions { Size = null });
        using var history = new MemoryHistory(device: null);
        var sizes = new List<long>(MeasurementCount);
        do
        {
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < UpdatesPerMeasurement; i++)
            {
                history.Update(TimeSpan.FromSeconds(1));
            }

            sizes.Add(GC.GetAllocatedBytesForCurrentThread() - allocatedBefore);
        }
        while (sizes[^1] != 0 && sizes.Count < MeasurementCount);

        Assert.True(sizes[^1] == 0, $"Bytes for each {UpdatesPerMeasurement} measurements: {string.Join(", ", sizes)}");
    }

    [Fact]
    public void TheRamIsWhatTheProcessUses()
    {
        using var memory = TestMemory.Use(new MemoryOptions { Size = null });
        using var history = new MemoryHistory(device: null);

        history.Update(TimeSpan.FromSeconds(1));

        var megabytes = history.Total.Span[history.LastIndex];
        Assert.InRange(megabytes, 1, Environment.WorkingSet / 1_000_000f * 2);
    }

    [Fact]
    public void TheEnginesOwnMemoryIsWhatItsBudgetsHaveInUse()
    {
        using var memory = TestMemory.Use(new MemoryOptions { Size = null });
        using var history = new MemoryHistory(device: null);
        var block = Memory.Heap.Allocate(10_000_000);

        history.Update(TimeSpan.FromSeconds(1));

        Assert.InRange(history.Budgeted.Span[history.LastIndex], 10, 20);
        Memory.Heap.Free(block);
    }

    [Theory]
    [InlineData("52341 9876 1200 1 0 4100 0\n", 9876)]
    [InlineData("1 2", 2)]
    public void TheResidentPagesAreTheSecondNumberOfLinuxStatm(string statm, long pageCount)
    {
        Assert.True(WorkingSet.TryGetResidentPageCount(System.Text.Encoding.UTF8.GetBytes(statm), out var found));
        Assert.Equal(pageCount, found);
    }

    [Theory]
    [InlineData("")]
    [InlineData("52341")]
    [InlineData("52341 pages")]
    public void StatmThatIsntNumbersGivesNoPages(string statm)
    {
        Assert.False(WorkingSet.TryGetResidentPageCount(System.Text.Encoding.UTF8.GetBytes(statm), out _));
    }
}
