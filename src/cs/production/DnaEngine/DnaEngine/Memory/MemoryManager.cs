// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe partial class MemoryManager : IDisposable
{
    private const int GpuMeasureFrames = 30;
    private const long Megabyte = MemoryOptions.Megabyte;

    private readonly ILogger _logger;
    private readonly int _id;
    private readonly MemoryBudget[] _budgets;
    private readonly List<OwnedAllocator> _allocatorIds = [];
    private readonly Dictionary<int, int> _threadIndexes = [];
    private readonly Lock _threadsGate = new();
    private readonly MemoryBlock _threads;
    private bool _isDisposed;

    private MemoryManager(
        MemoryOptions options,
        long size,
        long recommendedSize,
        ILogger logger)
    {
        _logger = logger;
        _id = MemoryRegistry.AddMemory(this);
        if (_id == 0)
        {
            Environment.FailFast($"The engine has {MemoryRegistry.MaximumMemoryCount} memory modules at most.");
        }

        Size = size;
        RecommendedSize = recommendedSize;
        MinimumSize = options.MinimumSize;
        var instance = Instance;
        instance->EventCapacity = Math.Max(options.EventsPerThread, 1);
        instance->IsRecordingEvents = options.IsRecordingEvents ?? Checks.IsEnabled ? 1 : 0;

        var scale = (double)size / recommendedSize;
        var isUnified = Gpu.IsUnified;
        var budgets = new List<MemoryBudget>
        {
            AddBudget("Engine", options.EngineBudget, scale),
            AddBudget("Entities", options.EntitiesBudget, scale),
            AddBudget("Jobs", options.JobsBudget, scale),
            AddBudget("Frames", options.FramesBudget, scale),
            MemoryBudget.Create(_id, "GPU", (long)(options.GpuBudget * (isUnified ? scale : 1)), isMeasured: true)
        };
        foreach (var budget in options.Budgets)
        {
            budgets.Add(AddBudget(budget.Name, budget.Size, scale));
        }

        _budgets = [.. budgets];
        EngineBudget = _budgets[0];
        EntitiesBudget = _budgets[1];
        JobsBudget = _budgets[2];
        FramesBudget = _budgets[3];
        GpuBudget = _budgets[4];
        Heap = CreateHeap(EngineBudget, "Engine");
        Frame = MemoryFrame.Create(_id, FramesBudget, "Frames");
        _allocatorIds.Add(OwnedAllocator.Of(Frame.Id));
        _threads = Heap.Allocate<MemoryThreadState>(MemoryInstanceState.MaximumThreadCount);
        instance->Threads = (MemoryThreadState*)_threads.Address;
    }

    public CpuMemoryInfo Cpu => CpuMemoryInfo.Current;

    public GpuMemoryInfo Gpu => GpuMemoryInfo.Current;

    public long Size { get; }

    public long RecommendedSize { get; }

    public long MinimumSize { get; }

    public bool IsStruggling => Volatile.Read(ref Instance->OverBudgetCount) > 0;

    public long FrameNumber => Volatile.Read(ref Instance->Frame);

    public MemoryBudget EngineBudget { get; }

    public MemoryBudget EntitiesBudget { get; }

    public MemoryBudget JobsBudget { get; }

    public MemoryBudget FramesBudget { get; }

    public MemoryBudget GpuBudget { get; }

    public ReadOnlySpan<MemoryBudget> Budgets => _budgets;

    public MemoryHeap Heap { get; }

    public MemoryFrame Frame { get; }

    public bool IsRecordingEvents
    {
        get => Volatile.Read(ref Instance->IsRecordingEvents) != 0;
        set => Volatile.Write(ref Instance->IsRecordingEvents, value ? 1 : 0);
    }

    private MemoryInstanceState* Instance => MemoryRegistry.GetInstance(_id);

    public static Result<MemoryManager> Create(MemoryOptions options, ILogger logger)
    {
        var totalRam = CpuMemoryInfo.Current.TotalRam;
        var isUnified = GpuMemoryInfo.Current.IsUnified;
        var recommended = options.EngineBudget + options.EntitiesBudget + options.JobsBudget + options.FramesBudget + (isUnified ? options.GpuBudget : 0);
        foreach (var budget in options.Budgets)
        {
            recommended += budget.Size;
        }

        if (recommended <= 0 || options.MinimumSize < 0)
        {
            return new Error(ErrorCode.OutOfRange, $"The memory budgets add up to {recommended} bytes and the minimum is {options.MinimumSize}: both need to be more than nothing.");
        }

        if (options.MinimumSize > totalRam)
        {
            return new Error(ErrorCode.OutOfMemory, $"The game needs at least {options.MinimumSize / Megabyte} MB of memory, and this computer has {totalRam / Megabyte} MB.");
        }

        var size = options.Size ?? recommended;
        if (size < options.MinimumSize)
        {
            LogSizeRaised(logger, size / Megabyte, options.MinimumSize / Megabyte);
            size = options.MinimumSize;
        }
        else if (size > totalRam)
        {
            LogSizeLowered(logger, size / Megabyte, totalRam / Megabyte);
            size = totalRam;
        }

        return new MemoryManager(options, size, recommended, logger);
    }

    public MemoryBudget FindBudget(ReadOnlySpan<char> name)
    {
        var wanted = new Name(name);
        foreach (var budget in _budgets)
        {
            if (budget.Name == wanted)
            {
                return budget;
            }
        }

        return default;
    }

    public MemoryStack CreateStack(
        MemoryBudget budget,
        ReadOnlySpan<char> name,
        long capacity)
    {
        if (!CheckBudget(budget))
        {
            return default;
        }

        var stack = MemoryStack.Create(_id, budget, name, capacity, 0);
        AddAllocator(stack.Id);
        return stack;
    }

    public MemoryPool CreatePool(
        MemoryBudget budget,
        ReadOnlySpan<char> name,
        int blockSize,
        int alignment = 0)
    {
        if (!CheckBudget(budget))
        {
            return default;
        }

        var pool = MemoryPool.Create(_id, budget, name, blockSize, alignment == 0 ? Cpu.CacheLineSize : alignment, 0);
        AddAllocator(pool.Id);
        return pool;
    }

    public MemoryHeap CreateHeap(MemoryBudget budget, ReadOnlySpan<char> name)
    {
        if (!CheckBudget(budget))
        {
            return default;
        }

        var heap = MemoryHeap.Create(_id, budget, name, Cpu.CacheLineSize);
        AddAllocator(heap.Id);
        return heap;
    }

    public MemoryCallSite FindCallSite(int callSite)
    {
        return MemoryRegistry.FindCallSite(callSite);
    }

    public override string ToString()
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Memory budgets: {Size / Megabyte} MB in {_budgets.Length} budgets (recommended {RecommendedSize / Megabyte} MB, at least {MinimumSize / Megabyte} MB)");
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        OwnedAllocator[] allocatorIds;
        lock (_threadsGate)
        {
            allocatorIds = [.. _allocatorIds];
            _allocatorIds.Clear();
        }

        for (var i = allocatorIds.Length - 1; i >= 0; i--)
        {
            if (allocatorIds[i].IsAlive)
            {
                DestroyQuietly(allocatorIds[i].Id);
            }
        }

        foreach (var budget in _budgets)
        {
            budget.Destroy();
        }

        MemoryRegistry.RemoveMemory(_id);
    }

    internal static MemoryManager CreateDefault()
    {
        var options = new MemoryOptions { Size = null };
        var result = Create(options, NullLogger.Instance);
        return result.IsError ? new MemoryManager(options, options.MinimumSize, options.MinimumSize, NullLogger.Instance) : result.Value;
    }

    internal MemoryThreadState* GetThread()
    {
        var managedThreadId = Environment.CurrentManagedThreadId;
        MemoryThreadState* thread;
        lock (_threadsGate)
        {
            var instance = Instance;
            if (_isDisposed || instance->Threads == null)
            {
                return null;
            }

            if (_threadIndexes.TryGetValue(managedThreadId, out var index))
            {
                return instance->Threads + index;
            }

            index = instance->ThreadCount;
            if (index >= MemoryInstanceState.MaximumThreadCount)
            {
                return null;
            }

            thread = instance->Threads + index;
            *thread = default;
            thread->ManagedThreadId = managedThreadId;
            _threadIndexes.Add(managedThreadId, index);
            Volatile.Write(ref instance->ThreadCount, index + 1);
        }

        var events = Heap.Allocate<MemoryEvent>(Instance->EventCapacity);
        Volatile.Write(ref *(nint*)&thread->Events, (nint)events.Address);
        return thread;
    }

    internal void AddFrameStacks(MemoryThreadState* thread)
    {
        lock (_threadsGate)
        {
            if (thread->SingleFrameStackId != 0)
            {
                return;
            }

            var index = (int)(thread - Instance->Threads);
            var capacity = Math.Max(FramesBudget.Limit, MemoryPages.PageSize);
            Span<char> name = stackalloc char[Name.MaximumLength];
            thread->SingleFrameStackId = AddFrameStack(FormatName(name, "Thread ", index, string.Empty), capacity);
            thread->EvenFrameStackId = AddFrameStack(FormatName(name, "Thread ", index, " even"), capacity);
            thread->OddFrameStackId = AddFrameStack(FormatName(name, "Thread ", index, " odd"), capacity);
            _allocatorIds.Add(OwnedAllocator.Of(thread->SingleFrameStackId));
            _allocatorIds.Add(OwnedAllocator.Of(thread->EvenFrameStackId));
            _allocatorIds.Add(OwnedAllocator.Of(thread->OddFrameStackId));
        }
    }

    internal void BeginFrame()
    {
        var instance = Instance;
        var frame = Volatile.Read(ref instance->Frame) + 1;
        var threadCount = Volatile.Read(ref instance->ThreadCount);
        for (var i = 0; i < threadCount; i++)
        {
            var thread = instance->Threads + i;
            MemoryFrame.Clear(thread->SingleFrameStackId);
            MemoryFrame.Clear((frame & 1) == 0 ? thread->EvenFrameStackId : thread->OddFrameStackId);
        }

        Volatile.Write(ref instance->Frame, frame);
        if (frame % GpuMeasureFrames == 1 && Gpu.IsKnown)
        {
            GpuBudget.SetMeasured(Gpu.GetUsed());
        }
    }

    internal void OnOverBudget(MemoryBudget budget, long committed)
    {
        var limit = budget.Limit;
        if (Checks.IsEnabled && !budget.IsMeasured)
        {
            Checks.Fail($"The memory budget '{budget.Name}' went over its {limit / Megabyte} MB: {committed / Megabyte} MB are in use. The memory command lists what uses it.");
            return;
        }

        LogOverBudget(_logger, budget.Name.ToString(), committed / Megabyte, limit / Megabyte);
    }

    private static ReadOnlySpan<char> FormatName(
        Span<char> destination,
        string prefix,
        int index,
        string suffix)
    {
        _ = destination.TryWrite(CultureInfo.InvariantCulture, $"{prefix}{index}{suffix}", out var length);
        return destination[..length];
    }

    private int AddFrameStack(ReadOnlySpan<char> name, long capacity)
    {
        return MemoryStack.Create(_id, FramesBudget, name, capacity, Frame.Id).Id;
    }

    private MemoryBudget AddBudget(
        string name,
        long size,
        double scale)
    {
        var limit = (long)MemoryPages.RoundUp((nuint)Math.Max((long)(size * scale), MemoryPages.PageSize));
        return MemoryBudget.Create(_id, name, limit, isMeasured: false);
    }

    private void AddAllocator(int id)
    {
        if (id == 0)
        {
            return;
        }

        lock (_threadsGate)
        {
            if (_allocatorIds.Count == _allocatorIds.Capacity)
            {
                _ = _allocatorIds.RemoveAll(static owned => !owned.IsAlive);
            }

            _allocatorIds.Add(OwnedAllocator.Of(id));
        }
    }

    private bool CheckBudget(MemoryBudget budget)
    {
        if (budget.IsAlive && budget.State->MemoryId == _id && !budget.IsMeasured)
        {
            return true;
        }

        Checks.Fail($"An allocator was asked of a memory budget that isn't one of this memory's own, or that the engine only measures.");
        return false;
    }

    private static void DestroyQuietly(int id)
    {
        var state = MemoryRegistry.GetAllocator(id);
        if (state->IsAlive == 0)
        {
            return;
        }

        switch (state->Kind)
        {
            case MemoryAllocatorKind.Stack:
                MemoryStackOperations.Destroy(state);
                break;
            case MemoryAllocatorKind.Pool:
                MemoryPoolOperations.Destroy(state);
                break;
            case MemoryAllocatorKind.Heap:
                for (var i = 0; i < state->ChildCount; i++)
                {
                    DestroyQuietly(state->ChildIds[i]);
                }

                break;
        }

        MemoryRegistry.RemoveAllocator(id);
    }

    private readonly record struct OwnedAllocator(int Id, int Generation)
    {
        public bool IsAlive => MemoryRegistry.IsAllocatorAlive(Id, Generation);

        public static OwnedAllocator Of(int id)
        {
            return new OwnedAllocator(id, MemoryRegistry.GetAllocator(id)->Generation);
        }
    }

    [LoggerMessage(LogEventId.MemorySizeRaised, LogLevel.Warning, "The memory size asked for, {Size} MB, is less than the game needs: it has {Minimum} MB")]
    private static partial void LogSizeRaised(
        ILogger logger,
        long size,
        long minimum);

    [LoggerMessage(LogEventId.MemorySizeLowered, LogLevel.Warning, "The memory size asked for, {Size} MB, is more than this computer's {Ram} MB: it has {Ram} MB")]
    private static partial void LogSizeLowered(
        ILogger logger,
        long size,
        long ram);

    [LoggerMessage(LogEventId.MemoryOverBudget, LogLevel.Warning, "The memory budget '{Name}' went over its {Limit} MB: {Committed} MB are in use")]
    private static partial void LogOverBudget(
        ILogger logger,
        string name,
        long committed,
        long limit);
}
