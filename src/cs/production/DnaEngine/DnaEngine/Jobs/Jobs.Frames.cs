// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

public sealed partial class Jobs
{
    private readonly List<JobHandle> _mainThreadJobs = [];

    private readonly List<JobHandle> _waitingForAll = [];
    private readonly List<JobHandle> _replayed = [];

    private readonly List<JobSlot> _observing = [];

    private readonly List<long> _observedNumbers = [];

    private bool _isWaitingForAll;
    private bool _hasReplayDiverged;

    private long _frame;

    internal List<long> ObservedNumbers => _observedNumbers;

    internal long ScheduledCount => _scheduledCount;

    internal void ObserveFinishedJobs()
    {
        if (_isDisposed)
        {
            return;
        }

        BeginFrame();
        var slots = _slots;
        for (var i = 1; i < _slotCount; i++)
        {
            var slot = slots[i]!;
            if (slot.Number != 0 && !slot.IsObserved && Volatile.Read(ref slot.State) == JobState.Finished)
            {
                Observe(slot, isRecorded: true);
            }
        }

        _observedNumbers.Sort();
        ObserveFinishedDrawJobs();
    }

    internal void ObserveRecordedJobs(List<long> numbers, long? scheduledCount)
    {
        if (_isDisposed)
        {
            return;
        }

        BeginFrame();
        if (scheduledCount != null && scheduledCount != _scheduledCount)
        {
            ReportReplayDiverged(string.Create(
                CultureInfo.InvariantCulture,
                $"it scheduled {_scheduledCount} jobs by then, and the recorded run {scheduledCount}"));
        }

        var slots = _slots;
        for (var i = 1; i < _slotCount; i++)
        {
            var slot = slots[i]!;
            if (slot.Number != 0 && !slot.IsObserved && Volatile.Read(ref slot.State) != JobState.Free && numbers.BinarySearch(slot.Number) >= 0)
            {
                _replayed.Add(slot.Handle);
            }
        }

        if (_replayed.Count != numbers.Count)
        {
            ReportReplayDiverged(string.Create(
                CultureInfo.InvariantCulture,
                $"the recorded run learned of {numbers.Count} jobs that finished, and {numbers.Count - _replayed.Count} of those aren't jobs that it waits for"));
        }

        foreach (var handle in _replayed)
        {
            var slot = Find(handle);
            if (slot != null && !slot.IsObserved && WaitUntilFinished(slot))
            {
                Observe(slot, isRecorded: false);
            }
        }

        _replayed.Clear();
        ObserveFinishedDrawJobs();
    }

    internal void RunMainThreadJobs()
    {
        if (_isDisposed)
        {
            return;
        }

        var count = _mainThreadJobs.Count;
        var keptCount = 0;
        for (var i = 0; i < count; i++)
        {
            var handle = _mainThreadJobs[i];
            var slot = Find(handle);
            if (slot == null || slot.IsObserved)
            {
                continue;
            }

            if (AreDependenciesObserved(slot) && WaitUntilReady(slot))
            {
                RunOnMainThread(slot);
                continue;
            }

            _mainThreadJobs[keptCount++] = handle;
        }

        for (var i = count; i < _mainThreadJobs.Count; i++)
        {
            _mainThreadJobs[keptCount++] = _mainThreadJobs[i];
        }

        _mainThreadJobs.RemoveRange(keptCount, _mainThreadJobs.Count - keptCount);
        ReportFailure();
    }

    private void BeginFrame()
    {
        _frame++;
        _observedNumbers.Clear();
        FreeUnusedSlots();
    }

    private void ObserveFinishedDrawJobs()
    {
        var slots = _slots;
        for (var i = 1; i < _slotCount; i++)
        {
            var slot = slots[i]!;
            if (slot.Number == 0 &&
                !slot.IsObserved &&
                Volatile.Read(ref slot.State) == JobState.Finished &&
                AreDependenciesObserved(slot))
            {
                Observe(slot, isRecorded: false);
            }
        }
    }

    private bool AreDependenciesObserved(JobSlot slot)
    {
        for (var i = 0; i < slot.DependencyCount; i++)
        {
            if (Find(slot.Dependencies[i]) is { IsObserved: false })
            {
                return false;
            }
        }

        return true;
    }

    private void Observe(JobSlot slot, bool isRecorded)
    {
        var stack = _observing;
        stack.Add(slot);
        while (stack.Count > 0)
        {
            var observed = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            if (observed.IsObserved)
            {
                continue;
            }

            observed.IsObserved = true;
            if (isRecorded && observed.Number != 0)
            {
                _observedNumbers.Add(observed.Number);
            }

            for (var i = 0; i < observed.DependencyCount; i++)
            {
                if (Find(observed.Dependencies[i]) is { IsObserved: false } dependency)
                {
                    stack.Add(dependency);
                }
            }

            TryFree(observed);
        }
    }

    private void ReportReplayDiverged(string difference)
    {
        if (_hasReplayDiverged)
        {
            return;
        }

        _hasReplayDiverged = true;
        LogReplayDiverged(_logger, _frame, difference);
    }
}
