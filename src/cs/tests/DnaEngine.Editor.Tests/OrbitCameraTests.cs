// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Editor.Tests;

public sealed class OrbitCameraTests
{
    private static readonly Vector3 BoundsMin = new(-1, 0, -3);
    private static readonly Vector3 BoundsMax = new(5, 2, 1);

    [Theory]
    [InlineData(0.3f)]
    [InlineData(1)]
    [InlineData(3)]
    public void TheWholeModelIsVisibleFromEverySide(float aspectRatio)
    {
        var camera = new OrbitCamera();
        for (var i = 0; i < 100; i++)
        {
            camera.Turn(new Vector2(37, (i % 20) < 10 ? 41 : -41));
            var viewProjection = GetViewProjection(camera, aspectRatio);
            for (var corner = 0; corner < 8; corner++)
            {
                var position = new Vector3(
                    (corner & 1) == 0 ? BoundsMin.X : BoundsMax.X,
                    (corner & 2) == 0 ? BoundsMin.Y : BoundsMax.Y,
                    (corner & 4) == 0 ? BoundsMin.Z : BoundsMax.Z);
                var clip = Vector4.Transform(position, viewProjection);

                Assert.True(clip.W > 0);
                Assert.InRange(clip.X / clip.W, -1.001f, 1.001f);
                Assert.InRange(clip.Y / clip.W, -1.001f, 1.001f);
                Assert.InRange(clip.Z / clip.W, 0, 1);
            }
        }
    }

    [Fact]
    public void ItNeverTurnsUpsideDown()
    {
        var camera = new OrbitCamera();

        camera.Turn(new Vector2(0, 100000));

        Assert.InRange(camera.Pitch, 1.5f, MathF.PI / 2);
        var viewProjection = GetViewProjection(camera, 1);
        Assert.True(float.IsFinite(viewProjection.GetDeterminant()));
    }

    [Fact]
    public void DraggingRightTurnsTheFrontToTheRight()
    {
        var camera = new OrbitCamera();
        var front = new Vector3(2, 1, 1);
        var before = Vector4.Transform(front, GetViewProjection(camera, 1));

        camera.Turn(new Vector2(10, 0));

        var after = Vector4.Transform(front, GetViewProjection(camera, 1));
        Assert.True(after.X / after.W > before.X / before.W);
    }

    [Fact]
    public void ZoomingInComesNearerButNotInfinitely()
    {
        var camera = new OrbitCamera();
        var center = (BoundsMin + BoundsMax) / 2;
        var before = Vector3.Distance(camera.GetPosition(BoundsMin, BoundsMax, 1), center);

        camera.ZoomIn(2);
        Assert.True(Vector3.Distance(camera.GetPosition(BoundsMin, BoundsMax, 1), center) < before);

        camera.ZoomIn(100000);
        Assert.True(Vector3.Distance(camera.GetPosition(BoundsMin, BoundsMax, 1), center) > 0);
    }

    [Fact]
    public void TheCameraIsWhereItsPositionSays()
    {
        var camera = new OrbitCamera();

        _ = camera.GetCamera(BoundsMin, BoundsMax, 1.5f, out var world);

        Assert.Equal(camera.GetPosition(BoundsMin, BoundsMax, 1.5f), world.Translation);
    }

    private static Matrix4x4 GetViewProjection(OrbitCamera camera, float aspectRatio)
    {
        var camera3D = camera.GetCamera(BoundsMin, BoundsMax, aspectRatio, out var world);
        return camera3D.GetViewProjection(world, aspectRatio);
    }
}
