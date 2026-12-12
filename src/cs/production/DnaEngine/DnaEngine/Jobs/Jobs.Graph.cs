// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed partial class Jobs
{
    private readonly Lock _graphLock = new();

    private readonly List<JobSlot> _slotsToFree = [];

    private JobStore?[] _stores = new JobStore?[16];

    private object?[] _results = new object?[8];

    private JobSlot?[] _slots = new JobSlot?[64];
    private int _slotCount = 1;
    private int[] _freeSlots = new int[64];
    private int _freeSlotCount;

    private long _scheduledCount;

    private string? _failedJobName;
    private Exception? _failure;

    internal void Complete(JobSlot slot)
    {
        lock (_graphLock)
        {
            slot.State = JobState.Completing;
        }

        var dependents = slot.Dependents;
        var dependentCount = slot.DependentCount;
        for (var i = 0; i < dependentCount; i++)
        {
            var dependent = dependents[i];
            if (Interlocked.Decrement(ref dependent.PendingDependencies) == 0)
            {
                Ready(dependent);
            }
        }

        Volatile.Write(ref slot.State, JobState.Finished);
        WakeMainThread();
    }

    internal bool Fail(JobSlot slot, Exception exception)
    {
        var jobName = slot.Store?.JobName ?? nameof(Jobs);
        LogJobFailed(_logger, jobName, exception);
        lock (_graphLock)
        {
            if (_failure == null)
            {
                _failure = exception;
                _failedJobName = jobName;
            }
        }

        return true;
    }

    internal void UseData(
        JobSlot slot,
        JobDataUse use,
        bool isWrite)
    {
        use.Jobs = this;
        var handle = slot.Handle;
        AddDependency(slot, use.LastWriter);
        if (isWrite)
        {
            for (var i = 0; i < use.ReaderCount; i++)
            {
                AddDependency(slot, use.Readers[i]);
            }

            use.ReaderCount = 0;
            use.LastWriter = handle;
            return;
        }

        if (use.LastWriter == handle || use.Readers.AsSpan(0, use.ReaderCount).Contains(handle))
        {
            return;
        }

        if (use.ReaderCount == use.Readers.Length)
        {
            RemoveDoneReaders(use);
        }

        use.AddReader(handle);
    }

    internal void UseList(JobSlot slot, IJobList list)
    {
        if (!slot.HasList(list))
        {
            slot.AddList(list, list.Reserve(WorkerThreadCount + BackgroundThreadCount + 1, Math.Max(slot.BatchCount, 1)));
        }
    }

    internal void BeginBatch(JobSlot slot, int thread)
    {
        for (var i = 0; i < slot.ListCount; i++)
        {
            slot.Lists[i]!.BeginBatch(thread);
        }
    }

    internal void EndBatch(
        JobSlot slot,
        int thread,
        int batch)
    {
        for (var i = 0; i < slot.ListCount; i++)
        {
            slot.Lists[i]!.EndBatch(thread, slot.ListSegments[i] + batch);
        }
    }

    private TStore GetStore<TStore>()
        where TStore : JobStore, new()
    {
        var index = JobStoreIndex<TStore>.Value;
        if (index >= _stores.Length)
        {
            Array.Resize(ref _stores, Math.Max(_stores.Length * 2, index + 1));
        }

        return (TStore)(_stores[index] ??= new TStore());
    }

    private JobResults<TResult> GetResults<TResult>()
    {
        var index = JobResultsIndex<TResult>.Value;
        if (index >= _results.Length)
        {
            Array.Resize(ref _results, Math.Max(_results.Length * 2, index + 1));
        }

        return (JobResults<TResult>)(_results[index] ??= new JobResults<TResult>());
    }

    private JobResults<TResult>? FindResults<TResult>()
    {
        var index = JobResultsIndex<TResult>.Value;
        return index < _results.Length ? (JobResults<TResult>?)_results[index] : null;
    }

    private JobSlot RentSlot(JobKind kind, JobPoolKind pool)
    {
        JobSlot slot;
        if (_freeSlotCount > 0)
        {
            slot = _slots[_freeSlots[--_freeSlotCount]]!;
        }
        else
        {
            if (_slotCount == _slots.Length)
            {
                var slots = new JobSlot?[_slots.Length * 2];
                _slots.AsSpan().CopyTo(slots);
                Volatile.Write(ref _slots, slots);
            }

            slot = new JobSlot(this, _slotCount);
            _slots[_slotCount++] = slot;
        }

        slot.Kind = kind;
        slot.Pool = pool;
        slot.Number = IsDrawing ? 0 : ++_scheduledCount;
        slot.IsObserved = false;
        slot.Store = null;
        slot.StoreIndex = 0;
        slot.ResultIndex = 0;
        slot.Count = 0;
        slot.BatchSize = 0;
        slot.BatchCount = 0;
        slot.RunCount = 0;
        slot.RemainingBatches = 0;
        slot.DependencyCount = 0;
        slot.DependentCount = 0;
        slot.Users = 0;
        slot.ClearLists();

        slot.PendingDependencies = 1;
        Volatile.Write(ref slot.State, JobState.Waiting);
        return slot;
    }

    private JobSlot? Find(JobHandle handle)
    {
        if (handle.Slot <= 0 || handle.Slot >= _slotCount)
        {
            return null;
        }

        var slot = _slots[handle.Slot]!;
        return slot.Version == handle.Version ? slot : null;
    }

    private void AddDependency(JobSlot slot, JobHandle handle)
    {
        var dependency = Find(handle);
        if (dependency == null || dependency == slot || dependency.IsObserved || slot.HasDependency(handle))
        {
            return;
        }

        slot.AddDependency(handle);
        lock (_graphLock)
        {
            if (dependency.State >= JobState.Completing)
            {
                return;
            }

            dependency.AddDependent(slot);

            _ = Interlocked.Increment(ref slot.PendingDependencies);
        }
    }

    private void RemoveDoneReaders(JobDataUse use)
    {
        var count = 0;
        for (var i = 0; i < use.ReaderCount; i++)
        {
            var reader = use.Readers[i];
            if (Find(reader) is { IsObserved: false })
            {
                use.Readers[count++] = reader;
            }
        }

        use.ReaderCount = count;
    }

    private void SplitIntoRuns(JobSlot slot)
    {
        var threadCount = slot.Pool switch
        {
            JobPoolKind.Workers => WorkerThreadCount,
            JobPoolKind.Background => BackgroundThreadCount,
            _ => 1
        };

        var runCount = Math.Min(slot.BatchCount, threadCount);
        if (slot.Runs.Length < runCount)
        {
            slot.Runs = new JobBatchRun[threadCount];
        }

        for (var i = 0; i < runCount; i++)
        {
            ref var run = ref slot.Runs[i];
            run.Next = (int)((long)slot.BatchCount * i / runCount);
            run.End = (int)((long)slot.BatchCount * (i + 1) / runCount);
        }

        slot.RunCount = runCount;
    }

    private JobHandle Submit(JobSlot slot, JobHandle after)
    {
        var handle = slot.Handle;
        AddDependency(slot, after);
        if (slot.Store != null)
        {
            var list = new JobDataList(this, slot);
            slot.Store.ListJobData(slot.StoreIndex, ref list);
        }

        if (slot.Pool == JobPoolKind.MainThread)
        {
            _mainThreadJobs.Add(handle);
        }
        else if (!_isStartedThreads)
        {
            StartThreads();
        }

        if (Interlocked.Decrement(ref slot.PendingDependencies) == 0)
        {
            Ready(slot);
        }

        return handle;
    }

    private void Ready(JobSlot slot)
    {
        if (slot.Pool == JobPoolKind.MainThread)
        {
            Volatile.Write(ref slot.State, JobState.Queued);
            return;
        }

        if (slot.Kind == JobKind.Combine || (slot.Kind == JobKind.JobForEach && slot.RunCount == 0))
        {
            _ = Interlocked.Increment(ref slot.Users);
            Complete(slot);
            _ = Interlocked.Decrement(ref slot.Users);
            return;
        }

        var isBackground = slot.Pool == JobPoolKind.Background;
        var copies = slot.Kind == JobKind.JobForEach ? slot.RunCount : 1;
        _ = Interlocked.Add(ref slot.Users, copies);
        Volatile.Write(ref slot.State, JobState.Queued);
        (isBackground ? _backgroundQueue : _workerQueue).Enqueue(slot.Index, copies);
        if (!isBackground)
        {
            WakeMainThread();
        }
    }

    private void TryFree(JobSlot slot)
    {
        if (Volatile.Read(ref slot.Users) != 0)
        {
            _slotsToFree.Add(slot);
            return;
        }

        Free(slot);
    }

    private void FreeUnusedSlots()
    {
        var count = 0;
        for (var i = 0; i < _slotsToFree.Count; i++)
        {
            var slot = _slotsToFree[i];
            if (Volatile.Read(ref slot.Users) == 0)
            {
                Free(slot);
            }
            else
            {
                _slotsToFree[count++] = slot;
            }
        }

        _slotsToFree.RemoveRange(count, _slotsToFree.Count - count);
    }

    private void Free(JobSlot slot)
    {
        slot.Store?.Remove(slot.StoreIndex);
        slot.Store = null;
        slot.Version = unchecked(slot.Version + 1);
        Volatile.Write(ref slot.State, JobState.Free);
        if (_freeSlotCount == _freeSlots.Length)
        {
            Array.Resize(ref _freeSlots, _freeSlots.Length * 2);
        }

        _freeSlots[_freeSlotCount++] = slot.Index;
    }
}
