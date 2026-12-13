// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Runtime.ExceptionServices;

namespace bottlenoselabs.DnaEngine;

public abstract unsafe partial class Application
{
    private readonly List<long> _replayedJobNumbers = [];

    private long _recordedScheduledJobCount;

    public MemoryManager Memory { get; }

    public Jobs Jobs { get; }

    public World World { get; }

    private Jobs CreateJobs(ApplicationOptions options)
    {
        var jobs = new Jobs(_loggerFactory.CreateLogger<Jobs>(), options.JobWorkerThreadCount, options.BackgroundJobThreadCount, Memory)
        {
            JobFailed = OnJobFailed
        };

        WriteToLogFile(string.Create(
            CultureInfo.InvariantCulture,
            $"Jobs: {jobs.WorkerThreadCount} threads for the frames' jobs, which the main thread helps with while it waits, and {jobs.BackgroundThreadCount} for background jobs"));
        return jobs;
    }

    private MemoryManager CreateMemory(ApplicationOptions options)
    {
        var logger = _loggerFactory.CreateLogger<MemoryManager>();
        FrameworkLog.Logger = logger;
        var memoryOptions = options.Memory;
        memoryOptions.Size ??= MemoryCommandLine.GetSize(Environment.GetCommandLineArgs());
        var result = MemoryManager.Create(memoryOptions);
        if (!result.TryGetValue(out var memory))
        {
            Checks.Fail(logger, result.Error.Message);
            memory = MemoryManager.CreateDefault();
        }

        WriteToLogFile(Utf8Strings.ToString(memory));
        WriteToLogFile(Utf8Strings.ToString(memory.Cpu));
        WriteToLogFile(Utf8Strings.ToString(memory.Gpu));
        return memory;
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
