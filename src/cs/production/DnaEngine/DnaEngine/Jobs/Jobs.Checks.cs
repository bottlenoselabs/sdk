// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed partial class Jobs
{
    internal bool IsOnMainThread => Environment.CurrentManagedThreadId == MainThreadId && _mainThreadRunningJobCount == 0;

    internal void WaitForUse(JobDataUse use, bool isWrite)
    {
        if (Find(use.LastWriter) is { IsObserved: false })
        {
            Wait(use.LastWriter);
        }

        for (var i = 0; isWrite && i < use.ReaderCount; i++)
        {
            if (Find(use.Readers[i]) is { IsObserved: false })
            {
                Wait(use.Readers[i]);
            }
        }
    }

    internal void CheckMainThreadUse(JobDataUse use, bool isWrite)
    {
        if (Environment.CurrentManagedThreadId != MainThreadId || _mainThreadRunningJobCount > 0 || use.FailedCheckFrame == _frame)
        {
            return;
        }

        var runningUse = Find(use.LastWriter) is { IsObserved: false } ? "writes" : null;
        for (var i = 0; runningUse == null && isWrite && i < use.ReaderCount; i++)
        {
            if (Find(use.Readers[i]) is { IsObserved: false })
            {
                runningUse = "reads";
            }
        }

        if (runningUse == null)
        {
            return;
        }

        use.FailedCheckFrame = _frame;
        Checks.Fail(
            _logger,
            $"The main thread {(isWrite ? "writes" : "reads")} the {use.Kind} '{use.Name}' while a job that {runningUse} it may still run. Wait for the job with its handle's Wait first, or check that it's done with its IsDone.");
    }

    private bool CheckMainThread(string function)
    {
        if (!Checks.IsEnabled || (Environment.CurrentManagedThreadId == MainThreadId && _helpingJobCount == 0))
        {
            return true;
        }

        Checks.Fail(_logger, $"{function} is for the main thread, the one that runs the application, and not for other threads, such as a job's.");
        return false;
    }

    private bool CheckSchedule(string function)
    {
        if (!CheckMainThread(function))
        {
            return false;
        }

        if (!_isDisposed)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"{function} schedules no job after the application's jobs were disposed, at its end.");
        }

        return false;
    }

    private void ReportFailure()
    {
        if (Volatile.Read(ref _failure) == null)
        {
            return;
        }

        string jobName;
        Exception exception;
        lock (_graphLock)
        {
            jobName = _failedJobName!;
            exception = _failure!;
            _failedJobName = null;
            _failure = null;
        }

        JobFailed?.Invoke(jobName, exception);
    }

    [LoggerMessage(
        LogEventId.JobsStarted,
        LogLevel.Debug,
        "Started {WorkerThreadCount} threads for jobs, and {BackgroundThreadCount} for background jobs.")]
    private static partial void LogThreadsStarted(
        ILogger logger,
        int workerThreadCount,
        int backgroundThreadCount);

    [LoggerMessage(LogEventId.JobFailed, LogLevel.Error, "The job {Job} threw an exception.")]
    private static partial void LogJobFailed(
        ILogger logger,
        string job,
        Exception exception);

    [LoggerMessage(
        LogEventId.ReplayDiverged,
        LogLevel.Warning,
        "The replay goes differently from the recorded run from frame {Frame}: {Difference}. Jobs that use what isn't theirs, such as Application.Random, the time, or data that other jobs write without JobData, can make that.")]
    private static partial void LogReplayDiverged(
        ILogger logger,
        long frame,
        string difference);
}
