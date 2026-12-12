// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

public sealed partial class Jobs
{
    private readonly JobQueue _workerQueue = new();
    private readonly JobQueue _backgroundQueue = new();

    private readonly ManualResetEventSlim _wake = new(false, 0);

    private readonly Lock _stopLock = new();
    private readonly ManualResetEventSlim _threadsStopped = new(false, 0);
    private int _runningThreadCount;
    private bool _isStartedThreads;
    private bool _isDisposedThreads;

    private int _isMainThreadSleeping;

    [ThreadStatic]
    private static int _currentThreadIndex;

    [ThreadStatic]
    private static int _currentThreadJobDepth;

    private int _mainThreadRunningJobCount;

    private int _helpingJobCount;

    private long _visit;

    internal int RunningThreadCount
    {
        get
        {
            lock (_stopLock)
            {
                return _runningThreadCount;
            }
        }
    }

    internal static int CurrentThreadIndex => _currentThreadIndex;

    internal static bool IsCurrentThreadInJob => _currentThreadJobDepth > 0;

    private void StartThreads()
    {
        _isStartedThreads = true;
        for (var participant = 1; participant <= WorkerThreadCount; participant++)
        {
            StartThread(
                string.Create(CultureInfo.InvariantCulture, $"Jobs {participant}"),
                isBackground: false,
                _workerQueue,
                participant);
        }

        for (var participant = 1; participant <= BackgroundThreadCount; participant++)
        {
            StartThread(
                string.Create(CultureInfo.InvariantCulture, $"Background jobs {participant}"),
                isBackground: true,
                _backgroundQueue,
                WorkerThreadCount + participant);
        }

        LogThreadsStarted(_logger, WorkerThreadCount, BackgroundThreadCount);
    }

    private void StartThread(
        string name,
        bool isBackground,
        JobQueue queue,
        int participant)
    {
        lock (_stopLock)
        {
            _runningThreadCount++;
        }

        JobThread.Start(name, isBackground, () => RunThread(queue, participant));
    }

    private void RunThread(JobQueue queue, int participant)
    {
        _currentThreadIndex = participant;
        while (true)
        {
            var index = queue.Dequeue();
            if (index == JobQueue.Stop)
            {
                break;
            }

            Run(Volatile.Read(ref _slots)[index]!, participant);
        }

        lock (_stopLock)
        {
            if (--_runningThreadCount == 0 && !_isDisposedThreads)
            {
                _threadsStopped.Set();
            }
        }
    }

    private void Run(JobSlot slot, int participant)
    {
        _ = Interlocked.CompareExchange(ref slot.State, JobState.Running, JobState.Queued);
        _currentThreadJobDepth++;
        slot.Store!.Run(this, slot, participant);
        _currentThreadJobDepth--;
        _ = Interlocked.Decrement(ref slot.Users);
    }

    private void WakeMainThread()
    {
        Interlocked.MemoryBarrier();
        if (Volatile.Read(ref _isMainThreadSleeping) != 0)
        {
            _wake.Set();
        }
    }

    private void SleepUntilWoken(
        JobSlot slot,
        int state,
        bool isHelping)
    {
        _wake.Reset();
        _ = Interlocked.Exchange(ref _isMainThreadSleeping, 1);
        if (Volatile.Read(ref slot.State) < state && !(isHelping && _workerQueue.HasEntries))
        {
            _wake.Wait();
        }

        Volatile.Write(ref _isMainThreadSleeping, 0);
    }

    private bool WaitUntilReady(JobSlot slot)
    {
        while (Volatile.Read(ref slot.State) == JobState.Waiting)
        {
            if (_isDisposedThreads)
            {
                return false;
            }

            SleepUntilWoken(slot, JobState.Queued, isHelping: false);
        }

        return Volatile.Read(ref slot.State) == JobState.Queued;
    }

    private bool WaitUntilFinished(JobSlot slot)
    {
        if (Volatile.Read(ref slot.State) == JobState.Finished)
        {
            return true;
        }

        if (slot.Pool == JobPoolKind.MainThread)
        {
            return RunNow(slot);
        }

        if (_mainThreadJobs.Count > 0 && !RunMainThreadDependencies(slot, ++_visit))
        {
            return false;
        }

        while (Volatile.Read(ref slot.State) != JobState.Finished)
        {
            if (_isDisposedThreads)
            {
                return false;
            }

            if (_workerQueue.TryDequeue(out var index))
            {
                if (index == JobQueue.Stop)
                {
                    _workerQueue.EnqueueFirst(JobQueue.Stop, 1);
                    return false;
                }

                _mainThreadRunningJobCount++;
                _helpingJobCount++;
                Run(_slots[index]!, participant: 0);
                _helpingJobCount--;
                _mainThreadRunningJobCount--;
                continue;
            }

            SleepUntilWoken(slot, JobState.Finished, isHelping: true);
        }

        return true;
    }

    private bool RunMainThreadDependencies(JobSlot slot, long visit)
    {
        var handle = slot.Handle;
        for (var i = 0; i < slot.DependencyCount; i++)
        {
            var dependency = Find(slot.Dependencies[i]);
            if (dependency == null || dependency.Visit == visit || Volatile.Read(ref dependency.State) >= JobState.Completing)
            {
                continue;
            }

            dependency.Visit = visit;
            var canFinish = dependency.Pool == JobPoolKind.MainThread
                ? RunNow(dependency)
                : RunMainThreadDependencies(dependency, visit);
            if (!canFinish)
            {
                return false;
            }

            if (slot.Handle != handle)
            {
                return true;
            }
        }

        return true;
    }

    private bool RunNow(JobSlot slot)
    {
        var handle = slot.Handle;
        for (var i = 0; i < slot.DependencyCount; i++)
        {
            var dependency = Find(slot.Dependencies[i]);
            if (dependency != null && !WaitUntilFinished(dependency))
            {
                return false;
            }

            if (slot.Handle != handle)
            {
                return true;
            }
        }

        var state = Volatile.Read(ref slot.State);
        if (state == JobState.Queued)
        {
            RunOnMainThread(slot);
            return true;
        }

        if (state == JobState.Running && Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"The job {slot.Store?.JobName} of the main thread waits for a job that waits for it, which can't finish.");
        }

        return state == JobState.Finished;
    }

    private void RunOnMainThread(JobSlot slot)
    {
        _ = Interlocked.Increment(ref slot.Users);
        Volatile.Write(ref slot.State, JobState.Running);
        _mainThreadRunningJobCount++;
        if (slot.Kind == JobKind.JobForEach && slot.RunCount == 0)
        {
            Complete(slot);
        }
        else
        {
            _currentThreadJobDepth++;
            slot.Store!.Run(this, slot, participant: 0);
            _currentThreadJobDepth--;
        }

        _mainThreadRunningJobCount--;
        _ = Interlocked.Decrement(ref slot.Users);
        Observe(slot, isRecorded: false);
    }

    private void StopThreads()
    {
        if (!_isStartedThreads)
        {
            return;
        }

        _workerQueue.EnqueueFirst(JobQueue.Stop, WorkerThreadCount);
        _backgroundQueue.EnqueueFirst(JobQueue.Stop, BackgroundThreadCount);
        bool isRunning;
        lock (_stopLock)
        {
            isRunning = _runningThreadCount > 0;
        }

        if (isRunning)
        {
            _ = _threadsStopped.Wait(StopTimeout);
        }

        lock (_stopLock)
        {
            _isDisposedThreads = true;

            if (_runningThreadCount == 0)
            {
                _workerQueue.Dispose();
                _backgroundQueue.Dispose();
                _wake.Dispose();
                _threadsStopped.Dispose();
            }
        }
    }
}
