// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

public sealed class GpuModelPartTests
{
    private const float FieldOfView = MathF.PI / 3;
    private const float ScreenHeight = 1000;

    private static readonly GpuModelPart Ball = new("Ball", new GpuModelMaterial(), Matrix4x4.Identity, 0, 300, 0, 0)
    {
        LevelsOfDetail = [new(0, 300, 0), new(300, 150, 0.01f), new(450, 75, 0.04f)],
        BoundsMin = -Vector3.One,
        BoundsMax = Vector3.One
    };

    [Fact]
    public void ChoosesTheCoarsestLevelWhoseErrorIsSmallEnough()
    {
        var levels = Ball.LevelsOfDetail;
        Assert.Equal(levels[0], Ball.GetLevelOfDetail(0));
        Assert.Equal(levels[0], Ball.GetLevelOfDetail(0.009f));
        Assert.Equal(levels[1], Ball.GetLevelOfDetail(0.01f));
        Assert.Equal(levels[2], Ball.GetLevelOfDetail(float.PositiveInfinity));
        Assert.Equal(levels[0], Ball.GetLevelOfDetail(float.NaN));

        var part = new GpuModelPart("Square", new GpuModelMaterial(), Matrix4x4.Identity, 6, 6, 0, 0);
        Assert.Equal(new GpuModelLevelOfDetail(6, 6, 0), Assert.Single(part.LevelsOfDetail));
        Assert.Equal(new GpuModelLevelOfDetail(6, 6, 0), part.GetLevelOfDetail(1));
        Assert.Equal(new GpuModelLevelOfDetail(6, 6, 0), (part with { LevelsOfDetail = default }).GetLevelOfDetail(1));
    }

    [Fact]
    public void ChoosesByWhereTheCameraIs()
    {
        var levels = Ball.LevelsOfDetail;
        Assert.Equal(levels[0], Ball.GetLevelOfDetail(Matrix4x4.Identity, new Vector3(0, 0, 5), FieldOfView, ScreenHeight));
        Assert.Equal(levels[1], Ball.GetLevelOfDetail(Matrix4x4.Identity, new Vector3(0, 0, 20), FieldOfView, ScreenHeight));
        Assert.Equal(levels[2], Ball.GetLevelOfDetail(Matrix4x4.Identity, new Vector3(0, 0, 100), FieldOfView, ScreenHeight));

        Assert.Equal(levels[0], Ball.GetLevelOfDetail(Matrix4x4.Identity, Vector3.Zero, FieldOfView, ScreenHeight));
        Assert.Equal(levels[1], Ball.GetLevelOfDetail(Matrix4x4.CreateTranslation(100, 0, 0), new Vector3(100, 0, 20), FieldOfView, ScreenHeight));

        Assert.Equal(levels[1], Ball.GetLevelOfDetail(Matrix4x4.CreateScale(2), new Vector3(0, 0, 40), FieldOfView, ScreenHeight));
    }

    [Fact]
    public void ChoosingMakesNoGarbage()
    {
        var camera = new Vector3(0, 0, 20);
        Ball.GetLevelOfDetail(Matrix4x4.Identity, camera, FieldOfView, ScreenHeight);
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            Ball.GetLevelOfDetail(Matrix4x4.Identity, camera, FieldOfView, ScreenHeight);
            Ball.GetLevelOfDetail(0.02f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
    }
}
