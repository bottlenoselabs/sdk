// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class JobTests
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    [Fact]
    public void JobRuns()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var data = new JobData<int>(1, "Numbers");

        var handle = jobs.Schedule(new SetJob { Data = data, Value = 7 });
        handle.Wait();

        Assert.True(handle.IsValid);
        Assert.True(handle.IsDone);
        Assert.Equal(7, data[0]);
        Assert.Empty(logger.Messages);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(1000, 1)]
    [InlineData(1000, 64)]
    [InlineData(1000, 1000)]
    [InlineData(1000, 5000)]
    [InlineData(100_000, 7)]
    public void JobForEachRunsEachItemOnce(int count, int batchSize)
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 3, backgroundThreadCount: 1);
        var counts = new JobData<int>(count, "Counts");

        var handle = jobs.ScheduleForEach(new CountJob { Counts = counts }, count, batchSize);
        handle.Wait();

        Assert.True(handle.IsDone);
        Assert.Equal(-1, counts.AsSpan().IndexOfAnyExcept(1));
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void JobForEachOfTheOtherPoolsRunsEachItemOnce()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 2);
        var backgroundCounts = new JobData<int>(1000);
        var mainThreadCounts = new JobData<int>(1000);

        _ = jobs.Background.ScheduleForEach(new CountJob { Counts = backgroundCounts }, backgroundCounts.Length, 10);
        _ = jobs.MainThread.ScheduleForEach(new CountJob { Counts = mainThreadCounts }, mainThreadCounts.Length, 10);
        jobs.WaitAll();

        Assert.Equal(-1, backgroundCounts.AsSpan().IndexOfAnyExcept(1));
        Assert.Equal(-1, mainThreadCounts.AsSpan().IndexOfAnyExcept(1));
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void JobsThatWriteTheSameDataRunOneAfterAnother()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 4, backgroundThreadCount: 1);
        var total = new JobData<int>(1, "Total");

        for (var i = 0; i < 100; i++)
        {
            _ = jobs.Schedule(new IncrementJob { Total = total });
        }

        jobs.WaitAll();

        Assert.Equal(100, total[0]);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void JobsThatReadTheSameDataRunAtTheSameTime()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var readers = new Barrier(2);
        var data = new JobData<int>(1);
        var seen = new int[2];
        var areTogether = new bool[2];

        var writer = jobs.Schedule(new SetJob { Data = data, Value = 5 });
        var first = jobs.Schedule(new ReadTogetherJob { Data = data, Readers = readers, Seen = seen, AreTogether = areTogether, Reader = 0 });
        var second = jobs.Schedule(new ReadTogetherJob { Data = data, Readers = readers, Seen = seen, AreTogether = areTogether, Reader = 1 });
        jobs.Combine(first, second).Wait();

        Assert.Equal([5, 5], seen);
        Assert.Equal([true, true], areTogether);
        Assert.True(writer.IsDone);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void JobThatWritesDataWaitsForTheJobsThatReadItBefore()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 3, backgroundThreadCount: 1);
        var data = new JobData<int>(1);
        var turns = new Turns();
        var delay = TimeSpan.FromMilliseconds(50);

        var firstReader = jobs.Schedule(new TurnJob { Read = data, Turns = turns, Job = 0, Delay = delay });
        var secondReader = jobs.Schedule(new TurnJob { Read = data, Turns = turns, Job = 1, Delay = delay });
        var writer = jobs.Schedule(new TurnJob { Write = data, Turns = turns, Job = 2 });
        writer.Wait();

        Assert.Equal(3, turns.Of(2));
        Assert.True(firstReader.IsDone);
        Assert.True(secondReader.IsDone);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void MainThreadLearnsThatAJobIsDoneAtTheStartOfAFrame()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var ran = new ManualResetEventSlim();
        var data = new JobData<int>(1);

        var handle = jobs.Schedule(new SignalJob { Data = data, Ran = ran });
        Assert.True(ran.Wait(TimeLimit, TestContext.Current.CancellationToken));
        Thread.Sleep(10);

        Assert.False(handle.IsDone);

        Assert.True(RunFramesUntilDone(jobs, handle));
        Assert.Equal([1L], jobs.ObservedNumbers);
        Assert.Equal(1, data[0]);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void CombinedJobIsDoneWithTheJobsThatItCombines()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var first = new JobData<int>(1);
        var second = new JobData<int>(1);

        var firstHandle = jobs.Schedule(new SetJob { Data = first, Value = 1 });
        var secondHandle = jobs.Background.Schedule(new SetJob { Data = second, Value = 2 });
        jobs.Combine(firstHandle, secondHandle).Wait();

        Assert.True(firstHandle.IsDone);
        Assert.True(secondHandle.IsDone);
        Assert.Equal(1, first[0]);
        Assert.Equal(2, second[0]);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void JobsOfTheMainThreadRunAtTheStartOfAFrameInTheOrderTheyWereScheduledIn()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var numbers = new List<int>();

        var handles = new JobHandle[3];
        for (var i = 0; i < handles.Length; i++)
        {
            handles[i] = jobs.MainThread.Schedule(new AddToListJob { List = numbers, Number = i + 1 });
        }

        Assert.Empty(numbers);
        Assert.False(handles[0].IsDone);

        jobs.ObserveFinishedJobs();
        jobs.RunMainThreadJobs();

        Assert.Equal([1, 2, 3], numbers);
        Assert.All(handles, handle => Assert.True(handle.IsDone));
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void JobOfTheMainThreadRunsInTheFrameThatTheMainThreadLearnsThatWhatItWaitsForIsDone()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var gate = new ManualResetEventSlim();
        var model = new JobData<int>(1, "Model");
        var uploaded = new List<int>();

        var loading = jobs.Background.Schedule(new GatedJob { Write = model, Gate = gate, Value = 4 });
        var uploading = jobs.MainThread.Schedule(new UploadJob { Model = model, Uploaded = uploaded });
        jobs.ObserveFinishedJobs();
        jobs.RunMainThreadJobs();
        Assert.Empty(uploaded);

        gate.Set();
        var stopwatch = Stopwatch.StartNew();
        bool isLoaded;
        do
        {
            Thread.Sleep(1);
            jobs.ObserveFinishedJobs();
            isLoaded = loading.IsDone;
            jobs.RunMainThreadJobs();

            Assert.Equal(isLoaded ? 1 : 0, uploaded.Count);
        }
        while (!isLoaded && stopwatch.Elapsed < TimeLimit);

        Assert.Equal([4], uploaded);
        Assert.True(uploading.IsDone);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void WaitRunsTheJobsOfTheMainThreadThatAJobWaitsFor()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var data = new JobData<int>(1);
        var copy = new JobData<int>(1);

        var setting = jobs.MainThread.Schedule(new SetJob { Data = data, Value = 6 });
        var copying = jobs.Schedule(new CopyJob(data, copy));
        copying.Wait();

        Assert.Equal(6, copy[0]);
        Assert.True(setting.IsDone);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void ResultOfAJobIsTakenOnceAfterTheMainThreadLearnsThatTheJobIsDone()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var ran = new ManualResetEventSlim();

        var handle = jobs.Background.Schedule<SquareJob, long>(new SquareJob { Number = 9, Ran = ran });
        Assert.True(ran.Wait(TimeLimit, TestContext.Current.CancellationToken));
        Thread.Sleep(10);

        Assert.False(handle.IsDone);
        Assert.True(RunFramesUntilDone(jobs, handle));
        Assert.Equal(81, handle.TakeResult());
        Assert.Empty(logger.Messages);

        Assert.Equal(0, handle.TakeResult());
        Assert.Contains(logger.Messages, message => message.Contains("was taken already", StringComparison.Ordinal));
        Assert.False(default(JobHandle<long>).IsDone);
    }

    [Fact]
    public void TakingTheResultOfAJobThatIsNotDoneWaitsForIt()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);

        var handle = jobs.Background.Schedule<SquareJob, long>(new SquareJob { Number = 12 });

        Assert.Equal(144, handle.TakeResult());
        Assert.True(handle.IsDone);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void ResultsOutliveTheirJobs()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 3, backgroundThreadCount: 1);

        var handles = new JobHandle<long>[200];
        for (var i = 0; i < handles.Length; i++)
        {
            handles[i] = jobs.Schedule<SquareJob, long>(new SquareJob { Number = i });
        }

        jobs.WaitAll();
        for (var i = 0; i < handles.Length; i++)
        {
            _ = jobs.Schedule(new NothingJob());
        }

        jobs.WaitAll();
        for (var i = 0; i < handles.Length; i++)
        {
            Assert.Equal((long)i * i, handles[i].TakeResult());
        }

        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void JobOfTheMainThreadTakesTheResultOfTheJobThatItWaitsFor()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var taken = new List<string>();

        var reading = jobs.Background.Schedule<ReadJob, string>(new ReadJob { Text = "model" });
        var taking = jobs.MainThread.Schedule(new TakeJob { Reading = reading, Taken = taken }, after: reading);

        Assert.True(RunFramesUntilDone(jobs, taking));
        Assert.Equal(["model"], taken);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void ReplayLearnsOfTheJobsThatTheRecordedRunLearnedOf()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var firstRan = new ManualResetEventSlim();
        using var secondRan = new ManualResetEventSlim();
        var first = new JobData<int>(1);
        var second = new JobData<int>(1);

        var firstHandle = jobs.Schedule(new SignalJob { Data = first, Ran = firstRan });
        var secondHandle = jobs.Schedule(new SignalJob { Data = second, Ran = secondRan });
        Assert.True(firstRan.Wait(TimeLimit, TestContext.Current.CancellationToken));
        Assert.True(secondRan.Wait(TimeLimit, TestContext.Current.CancellationToken));
        Thread.Sleep(10);

        jobs.ObserveRecordedJobs([1], scheduledCount: 2);
        Assert.True(firstHandle.IsDone);
        Assert.False(secondHandle.IsDone);
        Assert.Equal(1, first[0]);

        jobs.ObserveRecordedJobs([], scheduledCount: null);
        Assert.False(secondHandle.IsDone);

        jobs.ObserveRecordedJobs([2], scheduledCount: 2);
        Assert.True(secondHandle.IsDone);
        Assert.Equal(1, second[0]);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void ReplayWaitsForTheJobsThatTheRecordedRunLearnedOf()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var gate = new ManualResetEventSlim();
        var model = new JobData<int>(1);

        var loading = jobs.Background.Schedule(new GatedJob { Write = model, Gate = gate, Value = 3 });

        var opener = new Thread(() =>
        {
            Thread.Sleep(100);
            gate.Set();
        });
        opener.Start();
        jobs.ObserveRecordedJobs([1], scheduledCount: 1);
        opener.Join();

        Assert.True(loading.IsDone);
        Assert.Equal(3, model[0]);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void ReplayThatGoesDifferentlyIsLoggedOnce()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);

        var handle = jobs.Schedule(new NothingJob());
        jobs.ObserveRecordedJobs([1, 2], scheduledCount: 2);
        jobs.ObserveRecordedJobs([5], scheduledCount: 7);

        var message = Assert.Single(logger.Messages);
        Assert.StartsWith("The replay goes differently from the recorded run from frame 1: it scheduled 1 jobs by then, and the recorded run 2.", message, StringComparison.Ordinal);
        Assert.True(handle.IsDone);
    }

    [Fact]
    public void JobsScheduledWhileDrawingAreOfNoRecording()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);

        jobs.IsDrawing = true;
        var drawing = jobs.Schedule(new NothingJob());
        jobs.IsDrawing = false;
        var updating = jobs.Schedule(new NothingJob());

        var observed = new List<long>();
        var stopwatch = Stopwatch.StartNew();
        while (!(drawing.IsDone && updating.IsDone) && stopwatch.Elapsed < TimeLimit)
        {
            Thread.Sleep(1);
            jobs.ObserveFinishedJobs();
            observed.AddRange(jobs.ObservedNumbers);
        }

        Assert.True(drawing.IsDone);
        Assert.Equal(1, jobs.ScheduledCount);
        Assert.Equal([1L], observed);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void ExceptionOfAJobGoesToTheMainThread()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var failures = new List<(string JobName, Exception Exception)>();
        jobs.JobFailed = (jobName, exception) => failures.Add((jobName, exception));

        var handle = jobs.Schedule(new ThrowJob());
        handle.Wait();

        var (jobName, exception) = Assert.Single(failures);
        Assert.Equal(nameof(ThrowJob), jobName);
        Assert.Equal("The job's own exception.", Assert.IsType<InvalidOperationException>(exception).Message);
        Assert.Equal($"The job {nameof(ThrowJob)} threw an exception.", Assert.Single(logger.Messages));
        Assert.True(handle.IsDone);
    }

    [Fact]
    public void JobForEachWithAnItemThatThrowsRunsItsOtherBatches()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var failures = new List<Exception>();
        jobs.JobFailed = (_, exception) => failures.Add(exception);
        var counts = new JobData<int>(100);

        jobs.ScheduleForEach(new CountJob { Counts = counts, ThrowingIndex = 15 }, counts.Length, 10).Wait();

        _ = Assert.Single(failures);
        for (var i = 0; i < counts.Length; i++)
        {
            Assert.Equal(i is >= 15 and < 20 ? 0 : 1, counts[i]);
        }
    }

    [Fact]
    public void MainThreadThatUsesDataWhileAJobWritesItIsChecked()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var gate = new ManualResetEventSlim();
        var positions = new JobData<int>(1, "Positions");

        var handle = jobs.Schedule(new GatedJob { Write = positions, Gate = gate, Value = 1 });
        _ = positions[0];

        _ = positions.AsSpan();
        gate.Set();
        handle.Wait();
        _ = positions[0];

        Assert.Equal(
            "The main thread writes the JobData 'Positions' while a job that writes it may still run. Wait for the job with its handle's Wait first, or check that it's done with its IsDone.",
            Assert.Single(logger.Messages));
    }

    [Fact]
    public void MainThreadThatWritesDataWhileAJobReadsItIsChecked()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var gate = new ManualResetEventSlim();
        var positions = new JobData<int>(1, "Positions");
        ReadOnlyJobData<int> readOnlyPositions = positions;

        var handle = jobs.Schedule(new GatedJob { Read = positions, Gate = gate });

        _ = readOnlyPositions[0];
        Assert.Empty(logger.Messages);
        positions[0] = 1;
        gate.Set();
        handle.Wait();

        Assert.Equal(
            "The main thread writes the JobData 'Positions' while a job that reads it may still run. Wait for the job with its handle's Wait first, or check that it's done with its IsDone.",
            Assert.Single(logger.Messages));
    }

    [Fact]
    public void JobThatSchedulesAJobIsChecked()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        var isScheduled = new bool[1];

        jobs.Schedule(new ScheduleJob { Jobs = jobs, IsScheduled = isScheduled }).Wait();

        Assert.False(isScheduled[0]);
        Assert.Equal(
            "Jobs.Schedule is for the main thread, the one that runs the application, and not for other threads, such as a job's.",
            Assert.Single(logger.Messages));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    public void JobForEachOfACountOrBatchSizeThatCantBeIsChecked(int count, int batchSize)
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);

        var handle = jobs.ScheduleForEach(new CountJob { Counts = new JobData<int>(1) }, count, batchSize);

        Assert.False(handle.IsValid);
        Assert.False(handle.IsDone);
        Assert.StartsWith("Jobs.ScheduleForEach of CountJob needs a count of 0 or more, and a batch size of 1 or more", Assert.Single(logger.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void DisposeStopsTheThreads()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 3, backgroundThreadCount: 2);
        Assert.Equal(0, jobs.RunningThreadCount);
        jobs.Schedule(new NothingJob()).Wait();
        Assert.Equal(5, jobs.RunningThreadCount);

        jobs.Dispose();

        Assert.Equal(0, jobs.RunningThreadCount);
        Assert.False(jobs.Schedule(new NothingJob()).IsValid);
        Assert.Equal(
            "Jobs.Schedule schedules no job after the application's jobs were disposed, at its end.",
            Assert.Single(logger.Messages));
    }

    private static bool RunFramesUntilDone(Jobs jobs, JobHandle handle)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < TimeLimit)
        {
            jobs.ObserveFinishedJobs();
            jobs.RunMainThreadJobs();
            if (handle.IsDone)
            {
                return true;
            }

            Thread.Sleep(1);
        }

        return false;
    }

    private partial struct NothingJob : IJob
    {
        public void Execute()
        {
        }
    }

    private partial struct SetJob : IJob
    {
        public JobData<int> Data;
        public int Value;

        public void Execute()
        {
            Data[0] = Value;
        }
    }

    private partial struct SignalJob : IJob
    {
        public JobData<int> Data;
        public ManualResetEventSlim Ran;

        public void Execute()
        {
            Data[0] = 1;
            Ran.Set();
        }
    }

    private partial struct SquareJob : IJob<long>
    {
        public int Number;
        public ManualResetEventSlim? Ran;

        public long Execute()
        {
            Ran?.Set();
            return (long)Number * Number;
        }
    }

    private partial struct ReadJob : IJob<string>
    {
        public string Text;

        public string Execute()
        {
            return Text;
        }
    }

    private partial struct TakeJob : IJob
    {
        public JobHandle<string> Reading;
        public List<string> Taken;

        public void Execute()
        {
            if (Reading.IsDone)
            {
                Taken.Add(Reading.TakeResult());
            }
        }
    }

    private partial struct CountJob : IJobForEach
    {
        public JobData<int> Counts;
        public int? ThrowingIndex;

        public void Execute(int index)
        {
            if (index == ThrowingIndex)
            {
                throw new InvalidOperationException("The job's own exception.");
            }

            Counts[index]++;
        }
    }

    private partial struct IncrementJob : IJob
    {
        public JobData<int> Total;

        public void Execute()
        {
            var total = Total[0];
            Thread.SpinWait(1000);
            Total[0] = total + 1;
        }
    }

    private partial struct ReadTogetherJob : IJob
    {
        public ReadOnlyJobData<int> Data;
        public Barrier Readers;
        public int[] Seen;
        public bool[] AreTogether;
        public int Reader;

        public void Execute()
        {
            Seen[Reader] = Data[0];
            AreTogether[Reader] = Readers.SignalAndWait(TimeLimit);
        }
    }

    private partial struct TurnJob : IJob
    {
        public ReadOnlyJobData<int> Read;
        public JobData<int>? Write;
        public Turns Turns;
        public int Job;
        public TimeSpan Delay;

        public void Execute()
        {
            Thread.Sleep(Delay);
            Turns.Take(Job);
        }
    }

    private partial struct GatedJob : IJob
    {
        public ReadOnlyJobData<int> Read;
        public JobData<int>? Write;
        public ManualResetEventSlim Gate;
        public int Value;

        public void Execute()
        {
            _ = Gate.Wait(TimeLimit);
            if (Read.Length > 0)
            {
                _ = Read[0];
            }

            if (Write != null)
            {
                Write[0] = Value;
            }
        }
    }

    private partial struct AddToListJob : IJob
    {
        public List<int> List;
        public int Number;

        public void Execute()
        {
            List.Add(Number);
        }
    }

    private partial struct UploadJob : IJob
    {
        public ReadOnlyJobData<int> Model;
        public List<int> Uploaded;

        public void Execute()
        {
            Uploaded.Add(Model[0]);
        }
    }

    private partial record struct CopyJob(ReadOnlyJobData<int> From, JobData<int> To) : IJob
    {
        public readonly void Execute()
        {
            To[0] = From[0];
        }
    }

    private partial struct ScheduleJob : IJob
    {
        public Jobs Jobs;
        public bool[] IsScheduled;

        public void Execute()
        {
            IsScheduled[0] = Jobs.Schedule(new NothingJob()).IsValid;
        }
    }

    private partial struct ThrowJob : IJob
    {
        public void Execute()
        {
            throw new InvalidOperationException("The job's own exception.");
        }
    }

    private sealed class Turns
    {
        private readonly int[] _ofJobs = new int[4];
        private int _count;

        public int Of(int job)
        {
            return Volatile.Read(ref _ofJobs[job]);
        }

        public void Take(int job)
        {
            Volatile.Write(ref _ofJobs[job], Interlocked.Increment(ref _count));
        }
    }

    private sealed class ProblemLogger : ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Warning;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Enqueue(formatter(state, exception));
        }
    }
}
