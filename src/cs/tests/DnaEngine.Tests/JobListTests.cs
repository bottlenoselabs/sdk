// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class JobListTests
{
    private const int EntityCount = 4_000;
    private const int SecondSystemOffset = 100_000;
    private const int WarmUpFrameCount = 200;
    private const int FramesPerMeasurement = 100;
    private const int MeasurementCount = 12;
    private const int LargeCount = 200_000;
    private const int LargeBatchSize = 30_000;
    private const int MainThreadItemCount = 10_000;
    private const int ShortCopyCount = 5_000;

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ASystemOnAllThreadsAddsItemsInTheOrderOfItsEntities(int workerThreadCount)
    {
        using var test = CreateTest(workerThreadCount);
        using var even = new JobList<int>(test.Jobs);

        test.World.Schedule(new FindEvenSystem { Even = even }).Wait();

        Assert.Equal(EntityCount / 2, even.Count);
        Assert.Equal(GetEvenNumbers(), ToList(even));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ASystemThatTheMainThreadRunsAddsToo()
    {
        using var test = CreateTest();
        using var even = new JobList<int>(test.Jobs);

        test.World.Run(new FindEvenSystem { Even = even });

        Assert.Equal(GetEvenNumbers(), ToList(even));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void TwoSystemsAddOneAfterTheOther()
    {
        using var test = CreateTest(workerThreadCount: 4);
        using var even = new JobList<int>(test.Jobs);

        var first = test.World.Schedule(new FindEvenSystem { Even = even });
        var second = test.World.Schedule(new FindEvenSystem { Even = even, Offset = SecondSystemOffset });
        first.Wait();
        second.Wait();

        Assert.Equal([.. GetEvenNumbers(), .. GetEvenNumbers().Select(static x => x + SecondSystemOffset)], ToList(even));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void TheMainThreadAddsBeforeAndAfterASystem()
    {
        using var test = CreateTest(workerThreadCount: 4);
        using var even = new JobList<int>(test.Jobs);

        even.Add(-1);
        even.Add(-2);
        test.World.Schedule(new FindEvenSystem { Even = even }).Wait();
        even.Add(-3);

        Assert.Equal([-1, -2, .. GetEvenNumbers(), -3], ToList(even));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void CopyToCopiesWhatFits()
    {
        using var test = CreateTest();
        using var even = new JobList<int>(test.Jobs);
        test.World.Schedule(new FindEvenSystem { Even = even }).Wait();
        var all = new int[even.Count + 3];
        var some = new int[100];

        Assert.Equal(even.Count, even.CopyTo(all));
        Assert.Equal(some.Length, even.CopyTo(some));

        Assert.Equal(GetEvenNumbers(), all[..even.Count]);
        Assert.Equal(GetEvenNumbers()[..some.Length], some);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ClearEmptiesTheListAndFramesMakeNoGarbage()
    {
        using var test = CreateTest(workerThreadCount: 4);
        using var even = new JobList<int>(test.Jobs);
        var copy = new int[EntityCount];
        RunFrames(test, even, copy, WarmUpFrameCount);

        var sizes = new List<long>(MeasurementCount);
        do
        {
            var start = GC.GetAllocatedBytesForCurrentThread();
            RunFrames(test, even, copy, FramesPerMeasurement);
            sizes.Add(GC.GetAllocatedBytesForCurrentThread() - start);
        }
        while (sizes[^1] != 0 && sizes.Count < MeasurementCount);

        Assert.True(sizes[^1] == 0, $"Bytes for each {FramesPerMeasurement} frames: {string.Join(", ", sizes)}");
        Assert.Equal(EntityCount / 2, even.Count);
        Assert.Equal(GetEvenNumbers(), ToList(even));
        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void AJobForEachAddsItemsInTheOrderOfItsIndexes(int workerThreadCount)
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount, backgroundThreadCount: 1);
        using var even = new JobList<int>(jobs, "Even");

        jobs.ScheduleForEach(new FindEvenJob { Even = even }, EntityCount, batchSize: 16).Wait();

        Assert.Equal("Even", even.Name);
        Assert.Equal(GetEvenNumbers(), ToList(even));
        Assert.Empty(logger.Messages);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ItemsThatFillManyBlocksKeepTheirOrder(int workerThreadCount)
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount, backgroundThreadCount: 1);
        using var numbers = new JobList<int>(jobs);
        int[] expected =
        [
            .. Enumerable.Range(0, LargeCount / 2).Select(static x => x * 2),
            .. Enumerable.Range(LargeCount, MainThreadItemCount),
        ];
        var copy = new int[expected.Length];
        var shortCopy = new int[ShortCopyCount];

        for (var run = 0; run < 3; run++)
        {
            numbers.Clear();
            jobs.ScheduleForEach(new FindEvenJob { Even = numbers }, LargeCount, LargeBatchSize).Wait();
            for (var i = 0; i < MainThreadItemCount; i++)
            {
                numbers.Add(LargeCount + i);
            }
        }

        Assert.Equal(expected.Length, numbers.Count);
        Assert.Equal(expected.Length, numbers.CopyTo(copy));
        Assert.Equal(expected, copy);
        Assert.Equal(ShortCopyCount, numbers.CopyTo(shortCopy));
        Assert.Equal(expected[..ShortCopyCount], shortCopy);
        Assert.Equal(expected, ToList(numbers));
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void AJobOnABackgroundThreadAddsItems()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 2);
        using var numbers = new JobList<int>(jobs);

        var first = jobs.Background.Schedule(new AddThreeJob { Numbers = numbers, First = 1 });
        var second = jobs.Background.Schedule(new AddThreeJob { Numbers = numbers, First = 4 });
        first.Wait();
        second.Wait();

        Assert.Equal([1, 2, 3, 4, 5, 6], ToList(numbers));
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void TheMainThreadCantReadAListThatASystemMayStillAddTo()
    {
        using var test = CreateTest(workerThreadCount: 1);
        using var even = new JobList<int>(test.Jobs, "Even");
        using var gate = new ManualResetEventSlim();

        var handle = test.World.Schedule(new FindEvenSystem { Even = even, Gate = gate });
        _ = even.Count;
        gate.Set();
        handle.Wait();

        Assert.Equal(
            "The main thread reads the JobList 'Even' while a job that writes it may still run. Wait for the job with its handle's Wait first, or check that it's done with its IsDone.",
            Assert.Single(test.Problems));
        Assert.Equal(GetEvenNumbers(), ToList(even));
    }

    private static WorldTest CreateTest(int workerThreadCount = 2)
    {
        var test = new WorldTest(workerThreadCount);
        for (var i = 0; i < EntityCount; i++)
        {
            _ = test.World.Create(new Position(i, 0));
        }

        return test;
    }

    private static void RunFrames(
        WorldTest test,
        JobList<int> even,
        int[] copy,
        int frameCount)
    {
        for (var frame = 0; frame < frameCount; frame++)
        {
            test.Jobs.ObserveFinishedJobs();
            test.World.BeginFrame(TimeSpan.FromSeconds(1 / 60.0));
            even.Clear();
            test.World.Schedule(new FindEvenSystem { Even = even }).Wait();
            _ = even.CopyTo(copy);
        }
    }

    private static int[] GetEvenNumbers()
    {
        return [.. Enumerable.Range(0, EntityCount / 2).Select(static x => x * 2)];
    }

    private static List<int> ToList(JobList<int> list)
    {
        var items = new List<int>();
        foreach (ref readonly var item in list)
        {
            items.Add(item);
        }

        return items;
    }

    private partial struct FindEvenSystem : ISystem
    {
        public JobList<int> Even;
        public int Offset;
        public ManualResetEventSlim? Gate;

        public void Execute(in Position position)
        {
            Gate?.Wait();
            var number = (int)position.Value.X;
            if (number % 2 == 0)
            {
                Even.Add(number + Offset);
            }
        }
    }

    private partial struct FindEvenJob : IJobForEach
    {
        public JobList<int> Even;

        public void Execute(int index)
        {
            if (index % 2 == 0)
            {
                Even.Add(index);
            }
        }
    }

    private partial struct AddThreeJob : IJob
    {
        public JobList<int> Numbers;
        public int First;

        public void Execute()
        {
            Numbers.Add(First);
            Numbers.Add(First + 1);
            Numbers.Add(First + 2);
        }
    }
}
