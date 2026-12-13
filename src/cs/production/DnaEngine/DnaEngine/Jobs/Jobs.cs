// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed partial class Jobs : IDisposable
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    private readonly ILogger _logger;
    private readonly bool _isOwningMemory;
    private bool _isDisposed;

    internal Jobs(
        ILogger logger,
        int? workerThreadCount = null,
        int? backgroundThreadCount = null,
        MemoryManager memory = default)
    {
        _logger = logger;
        _isOwningMemory = !memory.IsAlive;
        Memory = memory.IsAlive ? memory : MemoryManager.CreateDefault();
        ListHeap = Memory.CreateHeap(Memory.JobsBudget, "Job lists"u8);
        var cpu = CpuInfo.Current;
        WorkerThreadCount = Math.Max(workerThreadCount ?? (cpu.LogicalProcessorCount - 1), 1);
        BackgroundThreadCount = Math.Max(backgroundThreadCount ?? Math.Clamp(cpu.CoreCount / 4, 1, 4), 1);
        MainThreadId = Environment.CurrentManagedThreadId;
        Background = new JobPool(this, JobPoolKind.Background);
        MainThread = new JobPool(this, JobPoolKind.MainThread);
    }

    public MemoryManager Memory { get; }

    public JobPool Background { get; }

    public JobPool MainThread { get; }

    public int WorkerThreadCount { get; }

    public int BackgroundThreadCount { get; }

    internal int MainThreadId { get; set; }

    internal bool IsDrawing { get; set; }

    internal NativeHeap ListHeap { get; }

    internal Action<string, Exception>? JobFailed { get; set; }

    public JobHandle Schedule<TJob>(in TJob job, JobHandle after = default)
        where TJob : struct, IJob
    {
        return Schedule(job, after, JobPoolKind.Workers);
    }

    public JobHandle<TResult> Schedule<TJob, TResult>(in TJob job, JobHandle after = default)
        where TJob : struct, IJob<TResult>
    {
        return Schedule<TJob, TResult>(job, after, JobPoolKind.Workers);
    }

    public JobHandle ScheduleForEach<TJob>(
        in TJob job,
        int count,
        int batchSize,
        JobHandle after = default)
        where TJob : struct, IJobForEach
    {
        return ScheduleForEach(job, count, batchSize, after, JobPoolKind.Workers);
    }

    public JobHandle Combine(params ReadOnlySpan<JobHandle> handles)
    {
        if (!CheckSchedule("Jobs.Combine"))
        {
            return default;
        }

        var slot = RentSlot(JobKind.Combine, JobPoolKind.Workers);
        foreach (var handle in handles)
        {
            AddDependency(slot, handle);
        }

        return Submit(slot, default);
    }

    public void WaitAll()
    {
        if (!CheckMainThread("Jobs.WaitAll") || _isDisposed)
        {
            return;
        }

        var isOutermost = !_isWaitingForAll;
        var handles = isOutermost ? _waitingForAll : [];
        _isWaitingForAll = true;
        handles.Clear();

        handles.AddRange(_mainThreadJobs);
        var slots = _slots;
        for (var i = 1; i < _slotCount; i++)
        {
            var slot = slots[i]!;
            if (slot.Pool != JobPoolKind.MainThread && !slot.IsObserved && Volatile.Read(ref slot.State) != JobState.Free)
            {
                handles.Add(slot.Handle);
            }
        }

        foreach (var handle in handles)
        {
            var slot = Find(handle);
            if (slot != null && !slot.IsObserved && WaitUntilFinished(slot))
            {
                Observe(slot, isRecorded: false);
            }
        }

        handles.Clear();
        if (isOutermost)
        {
            _isWaitingForAll = false;
        }

        ReportFailure();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        StopThreads();
        if (_isOwningMemory)
        {
            Memory.Dispose();
        }
    }

    internal bool IsDone(JobHandle handle)
    {
        if (!CheckMainThread("JobHandle.IsDone"))
        {
            return false;
        }

        var slot = Find(handle);
        return slot == null || slot.IsObserved;
    }

    internal void Wait(JobHandle handle)
    {
        if (!CheckMainThread("JobHandle.Wait") || _isDisposed)
        {
            return;
        }

        var slot = Find(handle);
        if (slot != null && !slot.IsObserved && WaitUntilFinished(slot))
        {
            Observe(slot, isRecorded: false);
        }

        ReportFailure();
    }

    internal TResult TakeResult<TResult>(JobHandle<TResult> handle)
    {
        if (!CheckMainThread("JobHandle.TakeResult"))
        {
            return default!;
        }

        Wait(handle.Job);
        if (FindResults<TResult>() is { } results && results.TryTake(handle.ResultIndex, handle.ResultVersion, out var result))
        {
            return result;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, "JobHandle.TakeResult takes a job's result once, and this one was taken already. Set the handle to default after taking its result.");
        }

        return default!;
    }

    internal JobHandle Schedule<TJob>(
        in TJob job,
        JobHandle after,
        JobPoolKind pool)
        where TJob : struct, IJob
    {
        if (!CheckSchedule("Jobs.Schedule"))
        {
            return default;
        }

        var store = GetStore<JobOnceStore<TJob>>();
        var slot = RentSlot(JobKind.Job, pool);
        slot.Store = store;
        slot.StoreIndex = store.Add(job);
        return Submit(slot, after);
    }

    internal JobHandle<TResult> Schedule<TJob, TResult>(
        in TJob job,
        JobHandle after,
        JobPoolKind pool)
        where TJob : struct, IJob<TResult>
    {
        if (!CheckSchedule("Jobs.Schedule"))
        {
            return default;
        }

        var results = GetResults<TResult>();
        var store = GetStore<JobResultStore<TJob, TResult>>();
        store.Results ??= results;
        var slot = RentSlot(JobKind.Job, pool);
        slot.Store = store;
        slot.StoreIndex = store.Add(job);
        slot.ResultIndex = results.Add(out var resultVersion);
        var resultIndex = slot.ResultIndex;
        return new JobHandle<TResult>(Submit(slot, after), resultIndex, resultVersion);
    }

    internal JobHandle ScheduleBatches<TStore, TItem>(
        in TItem item,
        int batchCount,
        JobHandle after)
        where TStore : JobStore<TItem>, new()
        where TItem : struct
    {
        if (!CheckSchedule("World.Schedule"))
        {
            return default;
        }

        var store = GetStore<TStore>();
        var slot = RentSlot(JobKind.JobForEach, JobPoolKind.Workers);
        slot.Store = store;
        slot.StoreIndex = store.Add(item);
        slot.Count = batchCount;
        slot.BatchSize = 1;
        slot.BatchCount = batchCount;
        slot.RemainingBatches = batchCount;
        SplitIntoRuns(slot);
        return Submit(slot, after);
    }

    internal JobHandle ScheduleForEach<TJob>(
        in TJob job,
        int count,
        int batchSize,
        JobHandle after,
        JobPoolKind pool)
        where TJob : struct, IJobForEach
    {
        if (!CheckSchedule("Jobs.ScheduleForEach"))
        {
            return default;
        }

        if (Checks.IsEnabled && (count < 0 || batchSize < 1))
        {
            Checks.Fail(_logger, string.Create(
                CultureInfo.InvariantCulture,
                $"Jobs.ScheduleForEach of {typeof(TJob).Name} needs a count of 0 or more, and a batch size of 1 or more, not {count} and {batchSize}."));
            return default;
        }

        var store = GetStore<JobForEachStore<TJob>>();
        var slot = RentSlot(JobKind.JobForEach, pool);
        slot.Store = store;
        slot.StoreIndex = store.Add(job);
        slot.Count = Math.Max(count, 0);
        slot.BatchSize = Math.Max(batchSize, 1);
        slot.BatchCount = (int)(((long)slot.Count + slot.BatchSize - 1) / slot.BatchSize);
        slot.RemainingBatches = slot.BatchCount;
        SplitIntoRuns(slot);
        return Submit(slot, after);
    }
}
