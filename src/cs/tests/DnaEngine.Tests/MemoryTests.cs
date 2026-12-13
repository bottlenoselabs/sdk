// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Tests;

[Collection(nameof(MemoryTests))]
[CollectionDefinition(nameof(MemoryTests), DisableParallelization = true)]
public sealed unsafe class MemoryTests
{
    private const long Megabyte = MemoryOptions.Megabyte;
    private const int RepeatCount = 1000;

    [Fact]
    public void TheCpusMemoryIsKnown()
    {
        var cpu = CpuMemoryInfo.Current;

        Assert.True(cpu.TotalRam > 0);
        Assert.InRange(cpu.GetAvailableRam(), 1, cpu.TotalRam);
        Assert.True(BitOperations.IsPow2(cpu.PageSize));
        Assert.True(BitOperations.IsPow2(cpu.CacheLineSize));
        Assert.Equal(Environment.SystemPageSize, cpu.PageSize);
    }

    [Fact]
    public void AMacWithAppleSiliconHasMemoryThatItsGpuShares()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64, "Only Macs with Apple silicon are known to have unified memory");
        var gpu = GpuMemoryInfo.Current;
        GpuMemoryInfo.OnGpuDeviceMade();

        Assert.True(gpu.IsKnown);
        Assert.True(gpu.IsUnified);
        Assert.InRange(gpu.Budget, 1, CpuMemoryInfo.Current.TotalRam);
    }

    [Theory]
    [InlineData("MemTotal:       16314276 kB\nMemFree:         1093160 kB\nMemAvailable:    9876543 kB\n", "MemAvailable:", 9876543L * 1024)]
    [InlineData("MemTotal:       16314276 kB\nHugepagesize:       2048 kB\n", "Hugepagesize:", 2048L * 1024)]
    [InlineData("MemTotal:       16314276 kB\n", "MemAvailable:", 0L)]
    [InlineData("MemAvailable:   lots kB\n", "MemAvailable:", 0L)]
    public void LinuxMemoryInfoGivesItsNumbersInBytes(
        string text,
        string key,
        long bytes)
    {
        Assert.Equal(bytes, CpuMemoryInfo.GetLinuxMemoryInfoValue(System.Text.Encoding.UTF8.GetBytes(text), System.Text.Encoding.UTF8.GetBytes(key)));
    }

    [Fact]
    public void AnAllocatorLendsZeroedMemoryThatGrowsAndIsGivenBack()
    {
        using var memory = CreateMemory();
        using var allocator = Memory.CreateAllocator(Memory.EngineBudget, "Game"u8);

        var block = allocator.Allocate(100, alignment: 64);
        Assert.Equal(0, (nint)block.Address % 64);
        Assert.All(block.Bytes.ToArray(), static value => Assert.Equal(0, value));
        block.Bytes.Fill(7);
        var grown = allocator.Reallocate(block, 1000, alignment: 64);

        Assert.Equal(1000, grown.Length);
        Assert.All(grown.Bytes[..100].ToArray(), static value => Assert.Equal(7, value));
        Assert.All(grown.Bytes[100..].ToArray(), static value => Assert.Equal(0, value));
        Assert.Equal(1000, allocator.AllocatedBytes);
        allocator.Free(grown);
        Assert.Equal(0, allocator.AllocatedBytes);
        Assert.Equal(0, allocator.LiveCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(16)]
    [InlineData(128)]
    [InlineData(4096)]
    public void AnAllocatorAlignsEachBlockAndKeepsItsBytesWhenItMoves(int alignment)
    {
        using var memory = CreateMemory();
        using var allocator = Memory.CreateAllocator(Memory.EngineBudget, "Game"u8);
        var blocks = Enumerable.Range(1, 8).Select(i => allocator.Allocate(i * 3, alignment)).ToArray();
        Assert.All(blocks, block => Assert.Equal(0, (nint)block.Address % alignment));
        foreach (var block in blocks)
        {
            block.Bytes.Fill((byte)block.Length);
        }

        var grown = blocks.Select(block => allocator.Reallocate(block, 100_000, alignment)).ToArray();

        Assert.All(grown, block => Assert.Equal(0, (nint)block.Address % alignment));
        Assert.All(Enumerable.Range(0, grown.Length), i => Assert.All(grown[i].Bytes[..blocks[i].Length].ToArray(), value => Assert.Equal(blocks[i].Length, value)));
        foreach (var block in grown)
        {
            allocator.Free(block);
        }

        Assert.Equal(0, allocator.AllocatedBytes);
    }

    [Fact]
    public void AnAllocatorAlignsBlocksToThePageSize()
    {
        using var memory = CreateMemory();
        using var allocator = Memory.CreateAllocator(Memory.EngineBudget, "Game"u8);
        var pageSize = Environment.SystemPageSize;

        var block = allocator.Allocate(100, pageSize);
        var grown = allocator.Reallocate(block, 3 * pageSize, pageSize);

        Assert.Equal(0, (nint)block.Address % pageSize);
        Assert.Equal(0, (nint)grown.Address % pageSize);
        allocator.Free(grown);
    }

    [Fact]
    public void AHeapMergesTheBlocksItGetsBackSoBiggerOnesFit()
    {
        using var memory = CreateMemory();
        using var heap = Memory.CreateHeap(Memory.Allocator, "Game"u8);
        var first = heap.Allocate(10_000);
        var second = heap.Allocate(10_000);
        var third = heap.Allocate(10_000);

        heap.Free(first);
        heap.Free(second);
        var merged = heap.Allocate(20_000);

        Assert.True(merged.Address == first.Address || merged.Address == second.Address);
        heap.Free(merged);
        heap.Free(third);
    }

    [Fact]
    public void BudgetsAreSplitByWhatTheGameAsksForAndThePlayersSize()
    {
        var options = new MemoryOptions { Size = null, EngineBudget = 8 * Megabyte, EntitiesBudget = 8 * Megabyte, JobsBudget = 8 * Megabyte, FramesBudget = 8 * Megabyte, GpuBudget = 32 * Megabyte, MinimumSize = 8 * Megabyte };
        options.AddBudget("Level"u8, 32 * Megabyte);
        var recommended = 64 * Megabyte + (GpuMemoryInfo.Current.IsUnified ? 32 * Megabyte : 0);
        options.Size = recommended / 2;

        using var memory = CreateFrom(options);

        Assert.Equal(recommended, Memory.RecommendedSize);
        Assert.Equal(recommended / 2, Memory.Size);
        Assert.Equal(4 * Megabyte, Memory.EntitiesBudget.Limit);
        Assert.Equal(16 * Megabyte, Memory.FindBudget("Level"u8).Limit);
        Assert.Equal(default, Memory.FindBudget("Nothing"u8));
        Assert.Equal(6, Memory.Budgets.Length);
        Assert.False(Memory.IsStruggling);
    }

    [Fact]
    public void AGameThatNeedsMoreThanTheComputerHasDoesntStart()
    {
        var options = new MemoryOptions { MinimumSize = CpuMemoryInfo.Current.TotalRam + Megabyte };

        Memory.Shutdown();
        var result = Memory.Initialize(options);
        TestMemory.InitializeShared();

        Assert.True(result.IsError);
        Assert.Equal(ErrorCode.OutOfMemory, result.Error.Code);
    }

    [Fact]
    public void ThePlayersSizeIsAtLeastWhatTheGameNeeds()
    {
        var options = new MemoryOptions { Size = Megabyte, MinimumSize = 32 * Megabyte };

        using var memory = CreateFrom(options);

        Assert.Equal(32 * Megabyte, Memory.Size);
    }

    [Theory]
    [InlineData("--memory", "512", 512L * 1024 * 1024)]
    [InlineData("--memory=256", null, 256L * 1024 * 1024)]
    [InlineData("--memory", "lots", null)]
    public void ThePlayerSetsTheSizeInMegabytes(
        string first,
        string? second,
        long? size)
    {
        string[] arguments = second == null ? ["game", first] : ["game", first, second];

        Assert.Equal(size, MemoryCommandLine.GetSize(arguments));
    }

    [Fact]
    public void AStackGivesZeroedAlignedMemoryAndTakesItBackToAMark()
    {
        using var memory = CreateMemory();
        using var stack = Memory.CreateStack(Memory.Allocator, "Level"u8, Megabyte);

        var first = stack.Allocate<long>(4);
        first.Fill(-1);
        var mark = stack.Mark;
        var second = stack.Allocate(100, alignment: 64);
        Assert.Equal(0, (nint)Unsafe.AsPointer(ref second.Bytes[0]) % 64);
        Assert.All(second.Bytes.ToArray(), static value => Assert.Equal(0, value));
        stack.FreeToMark(mark);
        var third = stack.Allocate<long>(4);

        Assert.Equal(mark.Offset, stack.Used - 32);
        Assert.All(third.ToArray(), static value => Assert.Equal(0L, value));
        Assert.All(first.ToArray(), static value => Assert.Equal(-1L, value));
    }

    [Fact]
    public void AStackHasTwoEndsThatMeet()
    {
        using var memory = CreateMemory();
        using var stack = Memory.CreateStack(Memory.Allocator, "Level"u8, Environment.SystemPageSize);
        var half = Environment.SystemPageSize / 2;

        var lower = stack.Allocate(half);
        var upper = stack.AllocateUpper(half);

        Assert.Equal(half, lower.Length);
        Assert.Equal(half, upper.Length);
        Assert.Equal(Environment.SystemPageSize, stack.Used);
        Assert.True(lower.Address + half <= upper.Address);
        stack.Clear();
        Assert.Equal(0, stack.Used);
    }

    [Fact]
    public void APoolLendsEachOfItsAlignedBlocksFromOneBlockOfMemory()
    {
        using var memory = CreateMemory();
        using var pool = Memory.CreatePool(Memory.Allocator, "Matrices"u8, sizeof(Matrix4x4), 16);

        var blocks = Enumerable.Range(0, pool.BlockCount).Select(_ => (nint)pool.Allocate().Address).Order().ToArray();

        Assert.Equal(16, pool.BlockCount);
        Assert.True(pool.IsFull);
        Assert.All(blocks, static address => Assert.Equal(0, address % Memory.Cpu.CacheLineSize));
        Assert.All(blocks.Skip(1).Zip(blocks), pair => Assert.Equal(pool.BlockSize, pair.First - pair.Second));
    }

    [Fact]
    public void APoolLendsTheBlockItWasGivenBack()
    {
        using var memory = CreateMemory();
        using var pool = Memory.CreatePool(Memory.Allocator, "Matrices"u8, sizeof(Matrix4x4), 16);

        var first = pool.Allocate();
        pool.Free(first);
        var second = pool.Allocate();

        Assert.Equal(first, second);
        Assert.Equal(0, (nint)second.Address % Memory.Cpu.CacheLineSize);
        Assert.Equal(1, pool.LiveCount);
        pool.Free(second);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(16)]
    [InlineData(100)]
    [InlineData(65536)]
    [InlineData(1_000_000)]
    public void AHeapLendsAnySize(int size)
    {
        using var memory = CreateMemory();
        using var heap = Memory.CreateHeap(Memory.Allocator, "Game"u8);

        var block = heap.Allocate(size);
        block.Bytes.Fill(7);
        var other = heap.Allocate(size);

        Assert.Equal(size, block.Length);
        Assert.Equal(0, (nint)block.Address % MemoryHeap.DefaultAlignment);
        Assert.True(block.Address + size <= other.Address || other.Address + size <= block.Address);
        heap.Free(block);
        heap.Free(other);
    }

    [Fact]
    public void FrameMemoryLastsAFrameOrTwo()
    {
        using var memory = CreateMemory();
        var frame = Memory.Frame;

        var thisFrame = frame.Allocate(64);
        var nextFrame = frame.AllocateForNextFrame(64);
        nextFrame.Bytes.Fill(9);
        var used = GetFrameBytes();
        Memory.BeginFrame();

        Assert.Equal(128, used);
        Assert.Equal(64, GetFrameBytes());
        Assert.All(nextFrame.Bytes.ToArray(), static value => Assert.Equal(9, value));
        Assert.False(thisFrame.IsEmpty);
        Memory.BeginFrame();
        Assert.Equal(0, GetFrameBytes());
    }

    [Fact]
    public void EachThreadHasFrameMemoryOfItsOwn()
    {
        using var memory = CreateMemory();
        var addresses = new nint[4];

        Parallel.For(0, addresses.Length, new ParallelOptions { MaxDegreeOfParallelism = addresses.Length }, i =>
        {
            var block = Memory.Frame.Allocate(1024);
            block.Bytes.Fill((byte)i);
            Thread.Sleep(10);
            addresses[i] = block.Bytes[0] == (byte)i ? (nint)block.Address : 0;
        });

        Assert.DoesNotContain(0, addresses);
        Assert.Equal(addresses.Length, addresses.Distinct().Count());
    }

    [Fact]
    public void AllocatingAndFreeingMakesNoGarbage()
    {
        using var memory = CreateMemory();
        using var stack = Memory.CreateStack(Memory.Allocator, "Stack"u8, Megabyte);
        using var pool = Memory.CreatePool(Memory.Allocator, "Pool"u8, 64, 16);
        using var heap = Memory.CreateHeap(Memory.Allocator, "Heap"u8);
        AllocateAndFree(stack, pool, heap);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < RepeatCount; i++)
        {
            AllocateAndFree(stack, pool, heap);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void TheMemoryCountsWhatItsAllocatorsDoAndWhereFrom()
    {
        using var memory = CreateMemory();
        Memory.IsRecordingEvents = true;
        using var heap = Memory.CreateHeap(Memory.Allocator, "Game"u8);
        var block = heap.Allocate(100);
        heap.Free(block);

        var statistics = new MemoryAllocatorStatistics[Memory.AllocatorCount];
        var count = Memory.GetStatistics(statistics);
        var game = statistics.Take(count).Single(static allocator => allocator.Name == new Name("Game"u8));
        var events = new MemoryEvent[64];
        var eventCount = Memory.ReadEvents(events);
        var allocated = events.Take(eventCount).Last(e => e.Kind == MemoryEventKind.Allocate && e.Size == 100);

        Assert.Equal(1, game.AllocationCount);
        Assert.Equal(1, game.FreeCount);
        Assert.Equal(0, game.LiveCount);
        Assert.Equal(new Name("Engine"u8), game.Budget);
        var callSite = Memory.FindCallSite(allocated.CallSite);
        Assert.Equal(nameof(MemoryTests) + ".cs", System.Text.Encoding.UTF8.GetString(callSite.File));
        Assert.True(callSite.Line > 0);
        Assert.Equal(MemoryEventKind.Free, events[eventCount - 1].Kind);
    }

    [Fact]
    public void TheMemoryWritesItselfAsJson()
    {
        using var memory = CreateMemory();
        using var heap = Memory.CreateHeap(Memory.Allocator, "Game"u8);
        var block = heap.Allocate(100);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            Memory.WriteJson(writer);
        }

        using var json = JsonDocument.Parse(stream.ToArray());
        var root = json.RootElement;
        var game = root.GetProperty("allocators").EnumerateArray().Single(static allocator => allocator.GetProperty("name").GetString() == "Game");

        Assert.Equal(Memory.Size, root.GetProperty("size").GetInt64());
        Assert.Equal(Memory.Cpu.CacheLineSize, root.GetProperty("cpu").GetProperty("cacheLineSize").GetInt32());
        Assert.Equal(Memory.Budgets.Length, root.GetProperty("budgets").GetArrayLength());
        Assert.Equal(1, game.GetProperty("live").GetInt64());
        Assert.EndsWith(nameof(MemoryTests) + ".cs", game.GetProperty("liveBlocksFrom")[0].GetProperty("file").GetString(), StringComparison.Ordinal);
        heap.Free(block);
    }

    [Fact]
    public void TheTraceHasEachEventWithWhereItCameFrom()
    {
        using var memory = CreateMemory();
        Memory.IsRecordingEvents = true;
        using var pool = Memory.CreatePool(Memory.Allocator, "Bullets"u8, 32, 8);
        pool.Free(pool.Allocate());
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            Memory.WriteTrace(writer);
        }

        using var json = JsonDocument.Parse(stream.ToArray());
        var bullets = json.RootElement.GetProperty("events").EnumerateArray().Where(static e => e.GetProperty("allocatorName").GetString() == "Bullets").ToArray();

        Assert.Equal(["Allocate", "Free"], bullets.Select(static e => e.GetProperty("kind").GetString()));
        Assert.All(bullets, static e => Assert.EndsWith(nameof(MemoryTests) + ".cs", e.GetProperty("file").GetString(), StringComparison.Ordinal));
    }

    [Fact]
    public void AnAllocatorIsGoneWhenItsDisposedOf()
    {
        using var memory = CreateMemory();
        var pool = Memory.CreatePool(Memory.Allocator, "Pool"u8, 64, 16);
        var stack = Memory.CreateStack(Memory.Allocator, "Stack"u8, Megabyte);

        pool.Dispose();
        stack.Dispose();
        var reused = Memory.CreatePool(Memory.Allocator, "Reused"u8, 64, 16);

        Assert.False(pool.IsAlive);
        Assert.False(stack.IsAlive);
        Assert.True(reused.IsAlive);
        Assert.NotEqual(pool, reused);
    }

    [Fact]
    public void JobListsAndEntitiesUseTheirBudgets()
    {
        using var memory = CreateMemory();
        using var jobs = new Jobs(NullLogger.Instance, workerThreadCount: 2, backgroundThreadCount: 1);
        using var world = new World(jobs, NullLogger.Instance);
        using var list = new JobList<int>(jobs, "Numbers");
        for (var i = 0; i < 1000; i++)
        {
            _ = world.Create(new Transform3D(Matrix4x4.Identity));
            list.Add(i);
        }

        Assert.True(Memory.EntitiesBudget.Allocated > 0);
        Assert.True(Memory.JobsBudget.Allocated > 0);
        Assert.Equal(1000, list.Count);
    }

    [Fact]
    public void AMemoryStringHoldsUtf8()
    {
        using var memory = CreateMemory();
        using var text = MemoryAllocatedStringFixedSize.Create(Memory.Allocator, 64);

        Assert.True(text.Append("Héllo"u8));
        Assert.True(text.Append(", "u8));
        Assert.True(text.Append(42));
        Assert.True(text.Append(0.5f, "0.00"));

        Assert.Equal("Héllo, 420.50", Utf8Strings.ToString(text));
        Assert.Equal(14, text.Length);
        Assert.Equal(64, text.Capacity);
        text.Clear();
        Assert.True(text.IsEmpty);
    }

    [Fact]
    public void AMemoryStringFormatsNumbersWithoutGarbage()
    {
        using var memory = CreateMemory();
        using var text = MemoryAllocatedStringFixedSize.Create(Memory.Allocator, 128);
        var frame = 0L;
        var milliseconds = 1.25;
        Format(text, frame, milliseconds);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < RepeatCount; i++)
        {
            Format(text, ++frame, milliseconds);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal($"Frame {RepeatCount} took 1.250 ms", Utf8Strings.ToString(text));
    }

    [Fact]
    public void MemoryStringsWithTheSameTextAreEqual()
    {
        using var memory = CreateMemory();
        using var first = MemoryAllocatedStringFixedSize.Create(Memory.Allocator, 16);
        using var second = MemoryAllocatedStringFixedSize.Create(Memory.Allocator, 32);
        _ = first.Append("Level 1"u8);
        _ = second.AppendFormat("Level {0}"u8, 1);

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void AMemoryAllocatedStringDynamicSizeGrowsAndKeepsItsText()
    {
        using var memory = CreateMemory();
        using var text = MemoryAllocatedStringDynamicSize.Create(Memory.Allocator, 4);

        Assert.True(text.Append("Héllo"u8));
        Assert.True(text.Append(", "u8));
        Assert.True(text.Append(1234567890L));
        Assert.True(text.AppendFormat(" and {0:0.00}"u8, 0.5f));

        Assert.Equal("Héllo, 1234567890 and 0.50", Utf8Strings.ToString(text));
        Assert.InRange(text.Capacity, text.Length, int.MaxValue);
        text.Clear();
        Assert.True(text.IsEmpty);
        Assert.Equal(string.Empty, Utf8Strings.ToString(text));
    }

    [Fact]
    public void AMemoryAllocatedStringDynamicSizeMakesNoGarbageOnceItHasGrown()
    {
        using var memory = CreateMemory();
        using var text = MemoryAllocatedStringDynamicSize.Create(Memory.Allocator);
        var frame = 0L;
        Format(text, frame, 1.25);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < RepeatCount; i++)
        {
            Format(text, ++frame, 1.25);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal($"Frame {RepeatCount} took 1.250 ms", Utf8Strings.ToString(text));
    }

    [Fact]
    public void ATemplateWritesItsValuesInAnyOrderWithTheirFormats()
    {
        using var memory = CreateMemory();
        using var text = MemoryAllocatedStringFixedSize.Create(Memory.Allocator, 64);

        Assert.True(text.AppendFormat("{3}-{2}-{1:0.0}-{0:X2} {{x}}"u8, 255, 1.25, new Name("ship"u8), 'z'));

        Assert.Equal("z-ship-1.3-FF {x}", Utf8Strings.ToString(text));
    }

    [Fact]
    public void ADynamicSizeStringGrowsForATemplate()
    {
        using var memory = CreateMemory();
        using var text = MemoryAllocatedStringDynamicSize.Create(Memory.Allocator, 4);

        Assert.True(text.AppendFormat("Frame {0} of {1}"u8, 123456789, 987654321));

        Assert.Equal("Frame 123456789 of 987654321", Utf8Strings.ToString(text));
    }

    [Fact]
    public void AU8LiteralIsAName()
    {
        Name name = "Ship"u8;

        Assert.Equal(new Name("Ship"u8), name);
        Assert.Equal(name, Name.FromReadOnlySpan("Ship"u8));
    }

    [Fact]
    public void ANameIsAppendedToAndCleared()
    {
        var name = new Name("Ship"u8);

        Assert.True(name.AppendFormat(" {0}"u8, 7));
        Assert.True(name.Append(" of"u8));
        Assert.Equal("Ship 7 of", Utf8Strings.ToString(name));
        Assert.Equal(Name.MaximumLength, name.Capacity);
        name.Clear();
        Assert.True(name.IsEmpty);
        Assert.Equal(default, name);
    }

    private static TestMemory CreateFrom(in MemoryOptions options)
    {
        return TestMemory.Use(options);
    }

    private static TestMemory CreateMemory()
    {
        var options = new MemoryOptions { Size = null, EngineBudget = 64 * Megabyte, EntitiesBudget = 64 * Megabyte, JobsBudget = 16 * Megabyte, FramesBudget = 16 * Megabyte };
        return CreateFrom(options);
    }

    private static long GetFrameBytes()
    {
        var statistics = new MemoryAllocatorStatistics[Memory.AllocatorCount];
        var count = Memory.GetStatistics(statistics);
        return statistics.Take(count).Single(static allocator => allocator.Name == "Frame"u8).AllocatedBytes;
    }

    private static void AllocateAndFree(
        MemoryStack stack,
        MemoryPool pool,
        MemoryHeap heap)
    {
        var mark = stack.Mark;
        _ = stack.Allocate<int>(16);
        stack.FreeToMark(mark);
        pool.Free(pool.Allocate());
        heap.Free(heap.Allocate(200));
        heap.Free(heap.Allocate(100_000));
        _ = Memory.Frame.Allocate<int>(16);
        Memory.BeginFrame();
    }

    private static void Format(
        MemoryAllocatedStringFixedSize text,
        long frame,
        double milliseconds)
    {
        text.Clear();
        _ = text.AppendFormat("Frame {0} took {1:0.000} ms"u8, frame, milliseconds);
    }

    private static void Format(
        MemoryAllocatedStringDynamicSize text,
        long frame,
        double milliseconds)
    {
        text.Clear();
        _ = text.AppendFormat("Frame {0} took {1:0.000} ms"u8, frame, milliseconds);
    }
}
