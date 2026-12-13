// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory;

[PublicAPI]
public readonly unsafe partial struct MemoryManager : IEquatable<MemoryManager>, IDisposable
{
    private const int GpuMeasureFrames = 30;
    private const int DefaultBudgetCount = 5;
    private const long Megabyte = MemoryOptions.Megabyte;

    private static readonly ILogger?[] Loggers = new ILogger?[MemoryRegistry.MaximumMemoryCount];

    private readonly int _id;
    private readonly int _generation;

    private MemoryManager(int id, int generation)
    {
        _id = id;
        _generation = generation;
    }

    public bool IsAlive => MemoryRegistry.IsMemoryAlive(_id, _generation);

    public CpuMemoryInfo Cpu => CpuMemoryInfo.Current;

    public GpuMemoryInfo Gpu => GpuMemoryInfo.Current;

    public long Size => IsAlive ? Instance.Size : 0;

    public long RecommendedSize => IsAlive ? Instance.RecommendedSize : 0;

    public long MinimumSize => IsAlive ? Instance.MinimumSize : 0;

    public bool IsStruggling => IsAlive && Volatile.Read(ref Instance.OverBudgetCount) > 0;

    public long FrameNumber => IsAlive ? Volatile.Read(ref Instance.Frame) : 0;

    public MemoryBudget EngineBudget => GetBudget(0);

    public MemoryBudget EntitiesBudget => GetBudget(1);

    public MemoryBudget JobsBudget => GetBudget(2);

    public MemoryBudget FramesBudget => GetBudget(3);

    public MemoryBudget GpuBudget => GetBudget(4);

    public ReadOnlySpan<MemoryBudget> Budgets => IsAlive ? ((ReadOnlySpan<MemoryBudget>)Instance.Budgets)[..Instance.BudgetCount] : default;

    public MemoryHeap Heap => IsAlive ? Instance.Heap : default;

    public MemoryFrame Frame => IsAlive ? Instance.FrameAllocator : default;

    public bool IsRecordingEvents
    {
        get => IsAlive && Volatile.Read(ref Instance.IsRecordingEvents) != 0;
        set
        {
            if (IsAlive)
            {
                Volatile.Write(ref Instance.IsRecordingEvents, value ? 1 : 0);
            }
        }
    }

    internal int Id => _id;

    private ref MemoryInstanceState Instance => ref MemoryRegistry.GetInstance(_id);

    private ILogger Logger => Loggers[_id] ?? NullLogger.Instance;

    public static bool operator ==(MemoryManager left, MemoryManager right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryManager left, MemoryManager right)
    {
        return !left.Equals(right);
    }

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
            return Error.Create(ErrorCode.OutOfRange, "The memory budgets add up to {0} bytes and the minimum is {1}: both need to be more than nothing."u8, recommended, options.MinimumSize);
        }

        if (DefaultBudgetCount + options.Budgets.Length > MemoryInstanceBudgets.MaximumCount)
        {
            return Error.Create(ErrorCode.OutOfRange, "A game has at most {0} memory budgets of its own, and {1} were asked for."u8, MemoryInstanceBudgets.MaximumCount - DefaultBudgetCount, options.Budgets.Length);
        }

        if (options.MinimumSize > totalRam)
        {
            return Error.Create(ErrorCode.OutOfMemory, "The game needs at least {0} MB of memory, and this computer has {1} MB."u8, options.MinimumSize / Megabyte, totalRam / Megabyte);
        }

        var size = options.Size ?? recommended;
        if (size < options.MinimumSize)
        {
            MemoryLog.SizeRaised(logger, size / Megabyte, options.MinimumSize / Megabyte);
            size = options.MinimumSize;
        }
        else if (size > totalRam)
        {
            MemoryLog.SizeLowered(logger, size / Megabyte, totalRam / Megabyte);
            size = totalRam;
        }

        return Create(options, size, recommended, logger);
    }

    public MemoryBudget FindBudget(Name name)
    {
        foreach (var budget in Budgets)
        {
            if (budget.Name == name)
            {
                return budget;
            }
        }

        return default;
    }

    public MemoryStack CreateStack(
        MemoryBudget budget,
        Name name,
        long capacity)
    {
        return CheckBudget(budget) ? MemoryStack.Create(_id, budget, name, capacity, 0) : default;
    }

    public MemoryPool CreatePool(
        MemoryBudget budget,
        Name name,
        int blockSize,
        int alignment = 0)
    {
        return CheckBudget(budget) ? MemoryPool.Create(_id, budget, name, blockSize, alignment == 0 ? Cpu.CacheLineSize : alignment, 0) : default;
    }

    public MemoryHeap CreateHeap(MemoryBudget budget, Name name)
    {
        return CheckBudget(budget) ? MemoryHeap.Create(_id, budget, name, Cpu.CacheLineSize) : default;
    }

    public MemoryCallSite FindCallSite(int callSite)
    {
        return new MemoryCallSite(callSite);
    }

    public bool Equals(MemoryManager other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryManager other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    public override string ToString()
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Memory budgets: {Size / Megabyte} MB in {Budgets.Length} budgets (recommended {RecommendedSize / Megabyte} MB, at least {MinimumSize / Megabyte} MB)");
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        ref var instance = ref Instance;
        instance.ThreadsLock.Enter();
        Volatile.Write(ref instance.IsAlive, 0);
        instance.ThreadsLock.Exit();
        for (var id = MemoryRegistry.GetHighestAllocatorId(); id > 0; id--)
        {
            ref var state = ref MemoryRegistry.GetAllocator(id);
            if (state.IsAlive != 0 && state.MemoryId == _id)
            {
                DestroyQuietly(id);
            }
        }

        for (var i = 0; i < instance.BudgetCount; i++)
        {
            instance.Budgets[i].Destroy();
        }

        Loggers[_id] = null;
        MemoryRegistry.RemoveMemory(_id);
    }

    internal static MemoryManager CreateDefault()
    {
        var options = new MemoryOptions { Size = null };
        var result = Create(options, NullLogger.Instance);
        return result.IsError ? Create(options, options.MinimumSize, options.MinimumSize, NullLogger.Instance) : result.Value;
    }

    internal static MemoryManager FromId(int id)
    {
        return FromId(id, id == 0 ? 0 : MemoryRegistry.GetInstance(id).Generation);
    }

    internal static MemoryManager FromId(int id, int generation)
    {
        return new MemoryManager(id, generation);
    }

    internal ref MemoryThreadState GetThread()
    {
        var managedThreadId = Environment.CurrentManagedThreadId;
        ref var instance = ref Instance;
        ref var thread = ref Unsafe.NullRef<MemoryThreadState>();
        instance.ThreadsLock.Enter();
        if (instance.IsAlive != 0 && instance.Threads != null)
        {
            var count = instance.ThreadCount;
            for (var i = 0; i < count; i++)
            {
                if (instance.Threads[i].ManagedThreadId == managedThreadId)
                {
                    instance.ThreadsLock.Exit();
                    return ref instance.Threads[i];
                }
            }

            if (count < MemoryInstanceState.MaximumThreadCount)
            {
                thread = ref instance.Threads[count];
                thread = default;
                thread.Index = count;
                thread.ManagedThreadId = managedThreadId;
                Volatile.Write(ref instance.ThreadCount, count + 1);
            }
        }

        instance.ThreadsLock.Exit();
        if (Unsafe.IsNullRef(ref thread))
        {
            return ref thread;
        }

        var events = Heap.Allocate<MemoryEvent>(instance.EventCapacity);
        Volatile.Write(ref thread.Events, (nint)events.Address);
        return ref thread;
    }

    internal void AddFrameStacks(ref MemoryThreadState thread)
    {
        ref var instance = ref Instance;
        instance.ThreadsLock.Enter();
        if (thread.SingleFrameStackId == 0)
        {
            var index = thread.Index;
            var capacity = Math.Max(FramesBudget.Limit, MemoryPages.PageSize);
            thread.SingleFrameStackId = AddFrameStack(FormatName("Thread {0}"u8, index), capacity);
            thread.EvenFrameStackId = AddFrameStack(FormatName("Thread {0} even"u8, index), capacity);
            thread.OddFrameStackId = AddFrameStack(FormatName("Thread {0} odd"u8, index), capacity);
        }

        instance.ThreadsLock.Exit();
    }

    internal void BeginFrame()
    {
        if (!IsAlive)
        {
            return;
        }

        ref var instance = ref Instance;
        var frame = Volatile.Read(ref instance.Frame) + 1;
        var threadCount = Volatile.Read(ref instance.ThreadCount);
        for (var i = 0; i < threadCount; i++)
        {
            ref var thread = ref instance.Threads[i];
            MemoryFrame.Clear(thread.SingleFrameStackId);
            MemoryFrame.Clear((frame & 1) == 0 ? thread.EvenFrameStackId : thread.OddFrameStackId);
        }

        Volatile.Write(ref instance.Frame, frame);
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

        MemoryLog.OverBudget(Logger, budget.Name.ToString(), committed / Megabyte, limit / Megabyte);
    }

    private static MemoryManager Create(
        MemoryOptions options,
        long size,
        long recommendedSize,
        ILogger logger)
    {
        var id = MemoryRegistry.AddMemory();
        if (id == 0)
        {
            Environment.FailFast($"The engine has {MemoryRegistry.MaximumMemoryCount} memory modules at most.");
        }

        Loggers[id] = logger;
        var memory = FromId(id);
        ref var instance = ref memory.Instance;
        instance.Size = size;
        instance.RecommendedSize = recommendedSize;
        instance.MinimumSize = options.MinimumSize;
        instance.EventCapacity = Math.Max(options.EventsPerThread, 1);
        instance.IsRecordingEvents = options.IsRecordingEvents ?? Checks.IsEnabled ? 1 : 0;

        var scale = (double)size / recommendedSize;
        var isUnified = GpuMemoryInfo.Current.IsUnified;
        memory.AddBudget(CreateBudget(id, "Engine"u8, options.EngineBudget, scale));
        memory.AddBudget(CreateBudget(id, "Entities"u8, options.EntitiesBudget, scale));
        memory.AddBudget(CreateBudget(id, "Jobs"u8, options.JobsBudget, scale));
        memory.AddBudget(CreateBudget(id, "Frames"u8, options.FramesBudget, scale));
        memory.AddBudget(MemoryBudget.Create(id, "GPU"u8, (long)(options.GpuBudget * (isUnified ? scale : 1)), isMeasured: true));
        foreach (var budget in options.Budgets)
        {
            memory.AddBudget(CreateBudget(id, budget.Name, budget.Size, scale));
        }

        instance.Heap = memory.CreateHeap(memory.EngineBudget, "Engine"u8);
        instance.FrameAllocator = MemoryFrame.Create(id, memory.FramesBudget, "Frames"u8);
        instance.ThreadsBlock = instance.Heap.Allocate<MemoryThreadState>(MemoryInstanceState.MaximumThreadCount);
        instance.Threads = (MemoryThreadState*)instance.ThreadsBlock.Address;
        return memory;
    }

    private static MemoryBudget CreateBudget(
        int memoryId,
        Name name,
        long size,
        double scale)
    {
        var limit = (long)MemoryPages.RoundUp((nuint)Math.Max((long)(size * scale), MemoryPages.PageSize));
        return MemoryBudget.Create(memoryId, name, limit, isMeasured: false);
    }

    private static Name FormatName(ReadOnlySpan<byte> template, int index)
    {
        var name = default(Name);
        _ = name.AppendFormat(template, index);
        return name;
    }

    private static void DestroyQuietly(int id)
    {
        ref var state = ref MemoryRegistry.GetAllocator(id);
        if (state.IsAlive == 0)
        {
            return;
        }

        switch (state.Kind)
        {
            case MemoryAllocatorKind.Stack:
                MemoryStackOperations.Destroy(ref state);
                break;
            case MemoryAllocatorKind.Pool:
                MemoryPoolOperations.Destroy(ref state);
                break;
            case MemoryAllocatorKind.Heap:
                for (var i = 0; i < state.ChildCount; i++)
                {
                    var childId = state.ChildIds[i];
                    if (MemoryRegistry.GetAllocator(childId).ParentId == id)
                    {
                        DestroyQuietly(childId);
                    }
                }

                break;
        }

        MemoryRegistry.RemoveAllocator(id);
    }

    private void AddBudget(MemoryBudget budget)
    {
        ref var instance = ref Instance;
        instance.Budgets[instance.BudgetCount++] = budget;
    }

    private MemoryBudget GetBudget(int index)
    {
        return IsAlive && index < Instance.BudgetCount ? Instance.Budgets[index] : default;
    }

    private int AddFrameStack(Name name, long capacity)
    {
        return MemoryStack.Create(_id, FramesBudget, name, capacity, Frame.Id).Id;
    }

    private bool CheckBudget(MemoryBudget budget)
    {
        if (budget.IsAlive && budget.State.MemoryId == _id && !budget.IsMeasured)
        {
            return true;
        }

        Checks.Fail("An allocator was asked of a memory budget that isn't one of this memory's own, or that the engine only measures.");
        return false;
    }
}
