// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Tests;

[Collection(nameof(JobProcessTests))]
[CollectionDefinition(nameof(JobProcessTests), DisableParallelization = true)]
public sealed partial class JobProcessTests
{
    private const int MeasurementCount = 15;

    [Fact]
    public void ThreadsWithoutJobsSleep()
    {
        using var jobs = new Jobs(NullLogger.Instance, workerThreadCount: 4, backgroundThreadCount: 2);
        var counts = new JobData<int>(10_000);
        for (var i = 0; i < 10; i++)
        {
            _ = jobs.ScheduleForEach(new CountJob { Counts = counts }, counts.Length, 100);
            _ = jobs.Background.Schedule(new NothingJob());
        }

        jobs.WaitAll();

        var times = new List<double>(MeasurementCount);
        using var process = Process.GetCurrentProcess();
        do
        {
            process.Refresh();
            var start = process.TotalProcessorTime - JitInfo.GetCompilationTime();
            Thread.Sleep(300);
            process.Refresh();
            times.Add((process.TotalProcessorTime - JitInfo.GetCompilationTime() - start).TotalMilliseconds);
        }
        while (times[^1] >= 30 && times.Count < MeasurementCount);

        Assert.True(
            times[^1] < 30,
            string.Create(CultureInfo.InvariantCulture, $"Milliseconds of processor time in each 300 ms without jobs, but for compiling: {string.Join(", ", times)}"));
    }

    [Fact]
    public void FramesWithJobsMakeNoGarbage()
    {
        using var jobs = new Jobs(NullLogger.Instance, workerThreadCount: 3, backgroundThreadCount: 1);
        var positions = new JobData<int>(1000);
        var model = new JobData<int>(1);
        var uploaded = new JobData<int>(1);

        var sizes = MeasureGarbage(frameCount =>
        {
            for (var frame = 0; frame < frameCount; frame++)
            {
                jobs.ObserveFinishedJobs();
                jobs.RunMainThreadJobs();
                var moving = jobs.ScheduleForEach(new CountJob { Counts = positions }, positions.Length, 100);
                var loading = jobs.Background.Schedule(new CopyJob { From = positions, To = model });
                _ = jobs.MainThread.Schedule(new CopyJob { From = model, To = uploaded });
                var summing = jobs.Background.Schedule<SumJob, int>(new SumJob { Numbers = positions });
                jobs.Combine(moving, loading, summing).Wait();
                _ = summing.TakeResult();
            }
        });

        Assert.True(sizes[^1] == 0, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
    }

    [Fact]
    public void FramesWithSystemsMakeNoGarbage()
    {
        using var jobs = new Jobs(NullLogger.Instance, workerThreadCount: 3, backgroundThreadCount: 1);
        using var world = new World(jobs, NullLogger.Instance);
        for (var i = 0; i < 5_000; i++)
        {
            _ = world.Create(new Lifetime { Frames = i % 100 }, new Speed { Value = i });
        }

        world.AddSystem(new AgeSystem());
        world.AddSystem(new LimitSpeedSystem());
        world.AddSystem(new ReplaceSystem(), SystemPhase.LateUpdate);

        var sizes = MeasureGarbage(frameCount =>
        {
            for (var frame = 0; frame < frameCount; frame++)
            {
                jobs.ObserveFinishedJobs();
                world.BeginFrame(TimeSpan.FromSeconds(1.0 / 60));
                world.RunSystems();
            }
        });

        Assert.True(sizes[^1] == 0, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
        Assert.Equal(5_000, world.EntityCount);
    }

    [Fact]
    public void FramesWithTransformsMakeNoGarbage()
    {
        using var jobs = new Jobs(NullLogger.Instance, workerThreadCount: 3, backgroundThreadCount: 1);
        using var world = new World(jobs, NullLogger.Instance);
        for (var i = 0; i < 1_000; i++)
        {
            var parent = world.Create(new Transform3D(Matrix4x4.CreateTranslation(i, 0, 0)));
            var child = world.Create(new Transform3D(Matrix4x4.CreateRotationY(i)), new Speed { Value = i });
            world.SetParent(child, parent);
            var child2D = world.Create(new Transform2D(Matrix3x2.CreateRotation(i)));
            world.SetParent(child2D, world.Create(new Transform2D()));
        }

        world.AddSystem(new TurnSystem());

        var sizes = MeasureGarbage(frameCount =>
        {
            for (var frame = 0; frame < frameCount; frame++)
            {
                jobs.ObserveFinishedJobs();
                world.BeginFrame(TimeSpan.FromSeconds(1.0 / 60));
                world.RunSystems();
            }
        });

        Assert.True(sizes[^1] == 0, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
    }

    private static List<long> MeasureGarbage(Action<int> runFrames)
    {
        runFrames(1000);
        var sizes = new List<long>(MeasurementCount);
        do
        {
            var start = GC.GetTotalAllocatedBytes(precise: true);
            runFrames(100);
            sizes.Add(GC.GetTotalAllocatedBytes(precise: true) - start);
        }
        while (sizes[^1] != 0 && sizes.Count < MeasurementCount);

        return sizes;
    }

    private struct Lifetime
    {
        public int Frames;
    }

    private struct Speed
    {
        public float Value;
    }

    private partial struct TurnSystem : ISystem
    {
        public void Execute(
            ref Transform3D transform,
            in Speed speed,
            in FrameTime time)
        {
            transform.Matrix = Matrix4x4.CreateRotationY(speed.Value * time.DeltaSeconds) * transform.Matrix;
        }
    }

    private partial struct AgeSystem : ISystem
    {
        public void Execute(
            ref Lifetime lifetime,
            ref Speed speed,
            in FrameTime time)
        {
            lifetime.Frames--;
            speed.Value += time.DeltaSeconds;
        }
    }

    [Changed<Lifetime>]
    private partial struct LimitSpeedSystem : ISystem
    {
        public void Execute(ref Speed speed)
        {
            speed.Value = MathF.Min(speed.Value, 1_000);
        }
    }

    private partial struct ReplaceSystem : ISystem
    {
        public void Execute(
            Entity entity,
            in Lifetime lifetime,
            WorldChanges changes)
        {
            if (lifetime.Frames > 0)
            {
                return;
            }

            changes.Destroy(entity);
            var replacement = changes.Create();
            changes.Set(replacement, new Lifetime { Frames = 100 });
            changes.Set(replacement, new Speed());
        }
    }

    private partial struct NothingJob : IJob
    {
        public void Execute()
        {
        }
    }

    private partial struct CountJob : IJobForEach
    {
        public JobData<int> Counts;

        public void Execute(int index)
        {
            Counts[index]++;
        }
    }

    private partial struct SumJob : IJob<int>
    {
        public ReadOnlyJobData<int> Numbers;

        public int Execute()
        {
            var sum = 0;
            foreach (var number in Numbers.AsSpan())
            {
                sum += number;
            }

            return sum;
        }
    }

    private partial struct CopyJob : IJob
    {
        public ReadOnlyJobData<int> From;
        public JobData<int> To;

        public void Execute()
        {
            To[0] = From[0];
        }
    }
}
