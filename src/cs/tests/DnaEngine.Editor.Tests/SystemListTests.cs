// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Editor.Tests;

public sealed class SystemListTests : IDisposable
{
    private const string TransformSystemName = "TransformSystem<Transform3D>";

    private readonly Jobs _jobs = new(NullLogger.Instance, workerThreadCount: 1, backgroundThreadCount: 1);
    private readonly World _world;

    public SystemListTests()
    {
        _world = new World(_jobs, NullLogger.Instance) { IsMeasuringSystems = true };
    }

    [Theory]
    [InlineData("DriveSystem", "Drive")]
    [InlineData("TransformSystem<Transform3D>", "Transform<Transform3D>")]
    [InlineData("Physics", "Physics")]
    [InlineData("System", "System")]
    [InlineData("SystemsCheck", "SystemsCheck")]
    public void TheShortNameLeavesOutSystem(string name, string shortName)
    {
        Assert.Equal(shortName, SystemList.GetShortName(name));
    }

    [Fact]
    public void ASystemThatRanIsListedWithItsChunks()
    {
        _ = _world.Create(new Transform3D());
        var list = new SystemList();

        RunFrame();
        list.Update(_world);

        var row = Find(list);
        Assert.Equal("Transform<Transform3D>", row.ShortName);
        Assert.Equal(1, row.ChunkCount);
        Assert.True(row.IsListed);
        Assert.Equal(1, list.ListedCount);
        Assert.Equal(1, list.ChunkCount);
        Assert.Equal(row.ExecuteMilliseconds, list.ExecuteMilliseconds);
    }

    [Fact]
    public void ASystemThatNeverRanIsntListed()
    {
        var entity = _world.Create(new Transform3D());
        RunFrame();
        _world.Destroy(entity);
        RunFrame();
        var list = new SystemList();

        list.Update(_world);

        Assert.False(Find(list).IsListed);
        Assert.Equal(0, list.ListedCount);
    }

    [Fact]
    public void ASystemThatStoppedRunningLeavesTheListAfterAWhile()
    {
        var entity = _world.Create(new Transform3D());
        var list = new SystemList();
        RunFrame();
        list.Update(_world);
        _world.Destroy(entity);

        for (var frame = 1; frame < SystemRow.FramesListedAfterRun; frame++)
        {
            RunFrame();
            list.Update(_world);
        }

        var before = Find(list);
        RunFrame();
        list.Update(_world);

        Assert.True(before.IsListed);
        Assert.Equal(1, before.ChunkCount);
        Assert.False(Find(list).IsListed);
        Assert.Equal(0, list.ListedCount);
    }

    [Fact]
    public void ATimeGoesATenthOfTheWayToTheLastFrames()
    {
        var listed = new SystemRow("MoveSystem", "Move", 10, 2, 3, FramesSinceRun: 0);

        var slower = SystemList.Update(listed, new SystemMeasurement("MoveSystem", TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(12), 5));
        var skipped = SystemList.Update(listed, new SystemMeasurement("MoveSystem", TimeSpan.Zero, TimeSpan.Zero, 0));

        Assert.Equal(new SystemRow("MoveSystem", "Move", 11, 3, 5, FramesSinceRun: 0), slower);
        Assert.Equal(new SystemRow("MoveSystem", "Move", 9, 1.8f, 3, FramesSinceRun: 1), skipped);
    }

    [Fact]
    public void ASystemThatComesBackStartsFromItsNewTime()
    {
        var unlisted = new SystemRow("MoveSystem", "Move", 10, 2, 3, SystemRow.FramesListedAfterRun);

        var back = SystemList.Update(unlisted, new SystemMeasurement("MoveSystem", TimeSpan.FromMilliseconds(4), TimeSpan.FromMilliseconds(1), 7));

        Assert.Equal(new SystemRow("MoveSystem", "Move", 4, 1, 7, FramesSinceRun: 0), back);
    }

    public void Dispose()
    {
        _world.Dispose();
        _jobs.Dispose();
    }

    private static SystemRow Find(SystemList list)
    {
        foreach (var row in list.Rows)
        {
            if (row.Name == TransformSystemName)
            {
                return row;
            }
        }

        Assert.Fail($"{TransformSystemName} isn't in the list.");
        return default;
    }

    private void RunFrame()
    {
        _world.RunSystems();
        _world.BeginFrame(TimeSpan.FromSeconds(1 / 60.0));
    }
}
