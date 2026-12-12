// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Tests;

[Collection(nameof(CheckTests))]
public sealed unsafe class MemoryCheckTests : IDisposable
{
    private const long Megabyte = MemoryOptions.Megabyte;

    private readonly ILogger _logger = Checks.Logger;
    private readonly ListLoggerFactory _failures = new();

    public MemoryCheckTests()
    {
        Checks.Logger = _failures;
    }

    public void Dispose()
    {
        Checks.Logger = _logger;
        _failures.Dispose();
    }

    [Fact]
    public void ABlockGivenBackTwiceIsAProblem()
    {
        using var memory = CreateMemory();
        using var pool = memory.CreatePool(memory.EngineBudget, "Bullets"u8, 32);
        var block = pool.Allocate();
        pool.Free(block);

        pool.Free(block);

        Assert.Contains("that it isn't lending", Assert.Single(_failures.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void BlocksThatAreNeverGivenBackAreListedWithWhereTheyCameFrom()
    {
        using var memory = CreateMemory();
        var heap = memory.CreateHeap(memory.EngineBudget, "Game"u8);
        _ = heap.Allocate(10);
        _ = heap.Allocate(10);

        heap.Dispose();

        var message = Assert.Single(_failures.Messages);
        Assert.Contains("'Game' was disposed of with 2 blocks", message, StringComparison.Ordinal);
        Assert.Contains(nameof(MemoryCheckTests) + ".cs", message, StringComparison.Ordinal);
    }

    [Fact]
    public void FrameMemoryUsedAfterItsFrameIsAProblem()
    {
        using var memory = CreateMemory();
        var block = memory.Frame.Allocate(16);
        memory.BeginFrame();

        _ = block.Bytes;

        Assert.Contains("was only kept until frame 0", Assert.Single(_failures.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void AStackThatIsFullGivesNothing()
    {
        using var memory = CreateMemory();
        using var stack = memory.CreateStack(memory.EngineBudget, "Small"u8, MemoryPages.PageSize);
        _ = stack.Allocate(MemoryPages.PageSize / 2);
        _ = stack.AllocateUpper(MemoryPages.PageSize / 2);

        var block = stack.Allocate(1);

        Assert.True(block.IsEmpty);
        Assert.Contains("has 0 bytes left", Assert.Single(_failures.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void GoingOverABudgetIsAProblemAndTheMemoryStruggles()
    {
        var options = new MemoryOptions { Size = null, EngineBudget = 4 * Megabyte, EntitiesBudget = Megabyte, JobsBudget = Megabyte, FramesBudget = Megabyte };
        using var memory = CreateFrom(options);
        using var heap = memory.CreateHeap(memory.EngineBudget, "Game"u8);

        var block = heap.Allocate((int)(5 * Megabyte));

        Assert.False(block.IsEmpty);
        Assert.True(memory.IsStruggling);
        Assert.True(memory.EngineBudget.IsOver);
        Assert.Contains("'Engine' went over its 4 MB", Assert.Single(_failures.Messages), StringComparison.Ordinal);
        heap.Free(block);
        Assert.False(memory.IsStruggling);
        Assert.Equal(1, memory.EngineBudget.OverCount);
    }

    [Fact]
    public void AnAllocatorUsedAfterItsDisposedOfIsAProblem()
    {
        using var memory = CreateMemory();
        var pool = memory.CreatePool(memory.EngineBudget, "Bullets"u8, 32);
        pool.Dispose();

        var block = pool.Allocate();

        Assert.True(block.IsEmpty);
        Assert.Contains("after it was disposed of", Assert.Single(_failures.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void AFullMemoryStringKeepsWholeCharacters()
    {
        using var memory = CreateMemory();
        using var text = MemoryAllocatedStringFixedSize.Create(memory.Heap, 4);

        var isWhole = text.Append("abcé"u8);

        Assert.False(isWhole);
        Assert.Equal("abc", text.ToString());
        Assert.Contains("is full", Assert.Single(_failures.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void ATemplateThatAsksForAValueItWasNotGivenFailsACheck()
    {
        var name = default(Name);

        _ = name.AppendFormat("{0} and {1}"u8, 7);

        Assert.Equal("7 and ", name.ToString());
        Assert.Contains("it was given 1 values", Assert.Single(_failures.Messages), StringComparison.Ordinal);
    }

    private static MemoryManager CreateFrom(MemoryOptions options)
    {
        var result = MemoryManager.Create(options, NullLogger.Instance);
        Assert.False(result.IsError, result.Error.Message);
        return result.Value!;
    }

    private static MemoryManager CreateMemory()
    {
        var options = new MemoryOptions { Size = null, EngineBudget = 64 * Megabyte, EntitiesBudget = 16 * Megabyte, JobsBudget = 16 * Megabyte, FramesBudget = 16 * Megabyte };
        return CreateFrom(options);
    }
}
