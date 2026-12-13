// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text;

namespace bottlenoselabs.DnaEngine;

public abstract unsafe partial class Application
{
    private readonly List<long> _replayedJobNumbers = [];

    private long _recordedScheduledJobCount;

    private bool _isOwningMemory;

    public Jobs Jobs { get; }

    public World World { get; }

    private Jobs CreateJobs(ApplicationOptions options)
    {
        var jobs = new Jobs(_loggerFactory.CreateLogger<Jobs>(), options.JobWorkerThreadCount, options.BackgroundJobThreadCount)
        {
            JobFailed = OnJobFailed
        };

        WriteToLogFile(string.Create(
            CultureInfo.InvariantCulture,
            $"Jobs: {jobs.WorkerThreadCount} threads for the frames' jobs, which the main thread helps with while it waits, and {jobs.BackgroundThreadCount} for background jobs"));
        return jobs;
    }

    private void InitializeMemory(ApplicationOptions options)
    {
        var logger = _loggerFactory.CreateLogger(nameof(Memory));
        FrameworkLog.Logger = logger;
        _isOwningMemory = !Memory.IsInitialized;
        if (_isOwningMemory)
        {
            var memoryOptions = options.Memory;
            memoryOptions.Size ??= MemoryCommandLine.GetSize(Environment.GetCommandLineArgs());
            var result = Memory.Initialize(memoryOptions);
            if (result.IsError)
            {
                Checks.Fail(logger, result.Error.Message);
                Memory.InitializeDefault();
            }
        }

        Span<byte> summary = stackalloc byte[256];
        _ = Memory.TryFormat(summary, out var summaryLength);
        WriteToLogFile(Encoding.UTF8.GetString(summary[..summaryLength]));
        WriteToLogFile(Utf8Strings.ToString(Memory.Cpu));
        WriteToLogFile(Utf8Strings.ToString(Memory.Gpu));
    }

    private void ShutdownMemory()
    {
        if (_isOwningMemory)
        {
            Memory.Shutdown();
        }
    }

    private void BeginJobsFrame()
    {
        if (_inputReplay != null)
        {
            var isRecorded = _inputReplay.TryTakeJobsFinished(_replayedJobNumbers, out var scheduledCount);
            Jobs.ObserveRecordedJobs(_replayedJobNumbers, isRecorded ? scheduledCount : null);
        }
        else
        {
            Jobs.ObserveFinishedJobs();
            RecordJobsFinished();
        }

        Jobs.RunMainThreadJobs();
    }

    private void RecordJobsFinished()
    {
        var numbers = Jobs.ObservedNumbers;
        if (_inputRecorder == null || (numbers.Count == 0 && Jobs.ScheduledCount == _recordedScheduledJobCount))
        {
            return;
        }

        _recordedScheduledJobCount = Jobs.ScheduledCount;
        _inputRecorder.RecordJobsFinished(Jobs.ScheduledCount, CollectionsMarshal.AsSpan(numbers));
    }

    private static void OnJobFailed(string jobName, Exception exception)
    {
        ExceptionDispatchInfo.Throw(exception);
    }
}
