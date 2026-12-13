// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public static unsafe partial class Memory
{
    internal const int DefaultBudgetCount = 5;
    private const int GpuMeasureFrames = 30;
    private const long Megabyte = MemoryOptions.Megabyte;

    public static bool IsInitialized => MemoryRegistryFunctions.IsStateAlive();

    public static CpuMemoryInfo Cpu => CpuMemoryInfo.Current;

    public static GpuMemoryInfo Gpu => GpuMemoryInfo.Current;

    public static long Size => IsInitialized ? State.Size : 0;

    public static long RecommendedSize => IsInitialized ? State.RecommendedSize : 0;

    public static long MinimumSize => IsInitialized ? State.MinimumSize : 0;

    public static bool IsStruggling => IsInitialized && Volatile.Read(ref State.OverBudgetCount) > 0;

    public static long FrameNumber => IsInitialized ? Volatile.Read(ref State.Frame) : 0;

    public static MemoryBudget EngineBudget => GetBudget(0);

    public static MemoryBudget EntitiesBudget => GetBudget(1);

    public static MemoryBudget JobsBudget => GetBudget(2);

    public static MemoryBudget FramesBudget => GetBudget(3);

    public static MemoryBudget GpuBudget => GetBudget(4);

    public static ReadOnlySpan<MemoryBudget> Budgets => IsInitialized ? ((ReadOnlySpan<MemoryBudget>)State.Budgets)[..State.BudgetCount] : default;

    public static MemoryAllocator Allocator => IsInitialized ? State.Allocator : default;

    public static MemoryHeap Heap => IsInitialized ? State.Heap : default;

    public static MemoryFrame Frame => IsInitialized ? State.FrameAllocator : default;

    public static bool IsRecordingEvents
    {
        get => IsInitialized && Volatile.Read(ref State.IsRecordingEvents) != 0;
        set
        {
            if (IsInitialized)
            {
                Volatile.Write(ref State.IsRecordingEvents, value ? 1 : 0);
            }
        }
    }

    private static ref MemoryState State => ref MemoryRegistryFunctions.GetState();

    public static Result Initialize(in MemoryOptions options)
    {
        if (IsInitialized)
        {
            Checks.Fail("The memory is already initialized: shut it down before initializing it again."u8);
            return Result.Success;
        }

        var totalRam = CpuMemoryInfo.Current.TotalRam;
        var isUnified = GpuMemoryInfo.Current.IsUnified;
        var recommended = options.EngineBudget + options.EntitiesBudget + options.JobsBudget + options.FramesBudget + (isUnified ? options.GpuBudget : 0);
        foreach (ref readonly var budget in options.Budgets)
        {
            recommended += budget.Size;
        }

        if (recommended <= 0 || options.MinimumSize < 0)
        {
            return Error.Create(ErrorCode.OutOfRange, "The memory budgets add up to {0} bytes and the minimum is {1}: both need to be more than nothing."u8, recommended, options.MinimumSize);
        }

        if (options.MinimumSize > totalRam)
        {
            return Error.Create(ErrorCode.OutOfMemory, "The game needs at least {0} MB of memory, and this computer has {1} MB."u8, options.MinimumSize / Megabyte, totalRam / Megabyte);
        }

        var size = options.Size ?? recommended;
        if (size < options.MinimumSize)
        {
            MemoryLog.SizeRaised(size / Megabyte, options.MinimumSize / Megabyte);
            size = options.MinimumSize;
        }
        else if (size > totalRam)
        {
            MemoryLog.SizeLowered(size / Megabyte, totalRam / Megabyte);
            size = totalRam;
        }

        Initialize(options, size, recommended);
        return Result.Success;
    }

    public static void Shutdown()
    {
        if (!IsInitialized)
        {
            return;
        }

        ref var memory = ref State;
        memory.ThreadsLock.Enter();
        MemoryRegistryFunctions.EndMemory();
        memory.ThreadsLock.Exit();
        for (var id = MemoryRegistryFunctions.GetHighestAllocatorId(); id > 0; id--)
        {
            DestroyQuietly(id);
        }

        for (var i = 0; i < memory.BudgetCount; i++)
        {
            memory.Budgets[i].Destroy();
        }
    }

    public static MemoryBudget FindBudget(StringName name)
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

    public static MemoryAllocator CreateAllocator(MemoryBudget budget, StringName name)
    {
        return CheckBudget(budget) ? MemoryAllocator.Create(budget, name) : default;
    }

    public static MemoryStack CreateStack(
        MemoryAllocator allocator,
        StringName name,
        long capacity)
    {
        return CheckAllocator(allocator) ? MemoryStack.Create(allocator, name, capacity, 0) : default;
    }

    public static MemoryPool CreatePool(
        MemoryAllocator allocator,
        StringName name,
        int blockSize,
        int blockCount,
        int alignment = 0)
    {
        return CheckAllocator(allocator) ? MemoryPool.Create(allocator, name, blockSize, blockCount, alignment == 0 ? Cpu.CacheLineSize : alignment) : default;
    }

    public static MemoryHeap CreateHeap(MemoryAllocator allocator, StringName name)
    {
        return CheckAllocator(allocator) ? MemoryHeap.Create(allocator, name) : default;
    }

    public static MemoryCallSite FindCallSite(int callSite)
    {
        return new MemoryCallSite(callSite);
    }

    public static bool TryFormat(Span<byte> utf8Destination, out int bytesWritten)
    {
        bytesWritten = StringUtf8.Format(
            utf8Destination,
            "Memory budgets: {0} MB in {1} budgets (recommended {2} MB, at least {3} MB)"u8,
            4,
            Size / Megabyte,
            Budgets.Length,
            RecommendedSize / Megabyte,
            MinimumSize / Megabyte,
            out var isWhole);
        return isWhole;
    }

    internal static void InitializeDefault()
    {
        var options = new MemoryOptions { Size = null };
        var result = Initialize(options);
        if (result.IsError)
        {
            Initialize(options, options.MinimumSize, options.MinimumSize);
        }
    }

    internal static ref MemoryThreadState GetThread()
    {
        var managedThreadId = Environment.CurrentManagedThreadId;
        ref var memory = ref State;
        ref var thread = ref Unsafe.NullRef<MemoryThreadState>();
        memory.ThreadsLock.Enter();
        if (memory.IsAlive != 0 && memory.Threads != null)
        {
            var count = memory.ThreadCount;
            for (var i = 0; i < count; i++)
            {
                if (memory.Threads[i].ManagedThreadId == managedThreadId)
                {
                    memory.ThreadsLock.Exit();
                    return ref memory.Threads[i];
                }
            }

            if (count < MemoryState.MaximumThreadCount)
            {
                thread = ref memory.Threads[count];
                thread = default;
                thread.Index = count;
                thread.ManagedThreadId = managedThreadId;
                Volatile.Write(ref memory.ThreadCount, count + 1);
            }
        }

        memory.ThreadsLock.Exit();
        if (Unsafe.IsNullRef(ref thread))
        {
            return ref thread;
        }

        var events = Allocator.Allocate<MemoryEvent>(memory.EventCapacity);
        Volatile.Write(ref thread.Events, (nint)events.Address);
        return ref thread;
    }

    internal static void AddFrameStacks(ref MemoryThreadState thread)
    {
        ref var memory = ref State;
        memory.ThreadsLock.Enter();
        if (thread.SingleFrameStackId == 0)
        {
            var index = thread.Index;
            var capacity = memory.FrameSizePerThread;
            thread.SingleFrameStackId = AddFrameStack(FormatName("Thread {0}"u8, index), capacity);
            thread.EvenFrameStackId = AddFrameStack(FormatName("Thread {0} even"u8, index), capacity);
            thread.OddFrameStackId = AddFrameStack(FormatName("Thread {0} odd"u8, index), capacity);
        }

        memory.ThreadsLock.Exit();
    }

    internal static void BeginFrame()
    {
        if (!IsInitialized)
        {
            return;
        }

        ref var memory = ref State;
        var frame = Volatile.Read(ref memory.Frame) + 1;
        var threadCount = Volatile.Read(ref memory.ThreadCount);
        for (var i = 0; i < threadCount; i++)
        {
            ref var thread = ref memory.Threads[i];
            MemoryFrame.Clear(thread.SingleFrameStackId);
            MemoryFrame.Clear((frame & 1) == 0 ? thread.EvenFrameStackId : thread.OddFrameStackId);
        }

        Volatile.Write(ref memory.Frame, frame);
        if (frame % GpuMeasureFrames == 1 && Gpu.IsKnown)
        {
            GpuBudget.SetMeasured(Gpu.GetUsed());
        }
    }

    internal static void OnOverBudget(MemoryBudget budget, long committed)
    {
        var limit = budget.Limit;
        if (Checks.IsEnabled && !budget.IsMeasured)
        {
            Checks.Fail("The memory budget '{0}' went over its {1} MB: {2} MB are in use. The memory command lists what uses it."u8, budget.Name, limit / Megabyte, committed / Megabyte);
            return;
        }

        MemoryLog.OverBudget(budget.Name, committed / Megabyte, limit / Megabyte);
    }

    private static void Initialize(
        in MemoryOptions options,
        long size,
        long recommendedSize)
    {
        MemoryRegistryFunctions.BeginMemory();
        ref var memory = ref State;
        memory.Size = size;
        memory.RecommendedSize = recommendedSize;
        memory.MinimumSize = options.MinimumSize;
        memory.EventCapacity = Math.Max(options.EventsPerThread, 1);
        memory.IsRecordingEvents = options.IsRecordingEvents ?? Checks.IsEnabled ? 1 : 0;

        var scale = (double)size / recommendedSize;
        var isUnified = GpuMemoryInfo.Current.IsUnified;
        AddBudget(CreateBudget("Engine"u8, options.EngineBudget, scale));
        AddBudget(CreateBudget("Entities"u8, options.EntitiesBudget, scale));
        AddBudget(CreateBudget("Jobs"u8, options.JobsBudget, scale));
        AddBudget(CreateBudget("Frames"u8, options.FramesBudget, scale));
        AddBudget(MemoryBudget.Create("GPU"u8, (long)(options.GpuBudget * (isUnified ? scale : 1)), isMeasured: true));
        foreach (ref readonly var budget in options.Budgets)
        {
            AddBudget(CreateBudget(budget.Name, budget.Size, scale));
        }

        memory.FrameSizePerThread = Math.Max(options.FrameSizePerThread, Environment.SystemPageSize);
        memory.Allocator = CreateAllocator(EngineBudget, "Engine"u8);
        memory.Heap = CreateHeap(memory.Allocator, "Engine heap"u8);
        memory.FramesAllocator = CreateAllocator(FramesBudget, "Frames"u8);
        memory.FrameAllocator = MemoryFrame.Create(memory.FramesAllocator, "Frame"u8);
        memory.ThreadsBlock = memory.Allocator.Allocate<MemoryThreadState>(MemoryState.MaximumThreadCount);
        memory.Threads = (MemoryThreadState*)memory.ThreadsBlock.Address;
    }

    private static MemoryBudget CreateBudget(
        StringName name,
        long size,
        double scale)
    {
        var limit = Math.Max((long)(size * scale), Environment.SystemPageSize);
        return MemoryBudget.Create(name, limit, isMeasured: false);
    }

    private static StringName FormatName(ReadOnlySpan<byte> template, int index)
    {
        var name = default(StringName);
        _ = name.AppendFormat(template, index);
        return name;
    }

    private static void DestroyQuietly(int id)
    {
        if (MemoryRegistryFunctions.GetAllocator(id).IsAlive != 0)
        {
            MemoryAllocatorFunctions.Destroy(id);
        }
    }

    private static void AddBudget(MemoryBudget budget)
    {
        ref var memory = ref State;
        memory.Budgets[memory.BudgetCount++] = budget;
    }

    private static MemoryBudget GetBudget(int index)
    {
        return IsInitialized && index < State.BudgetCount ? State.Budgets[index] : default;
    }

    private static int AddFrameStack(StringName name, long capacity)
    {
        return MemoryStack.Create(State.FramesAllocator, name, capacity, Frame.Id).Id;
    }

    private static bool CheckBudget(MemoryBudget budget)
    {
        if (budget.IsAlive && !budget.IsMeasured)
        {
            return true;
        }

        Checks.Fail("An allocator was asked of a memory budget that the memory doesn't have, or that the engine only measures. Initialize the memory first."u8);
        return false;
    }

    private static bool CheckAllocator(MemoryAllocator allocator)
    {
        if (allocator.IsAlive)
        {
            return true;
        }

        Checks.Fail("A stack, pool or heap was asked of a memory allocator that was disposed of, or never made. Make one with Memory.CreateAllocator."u8);
        return false;
    }
}
