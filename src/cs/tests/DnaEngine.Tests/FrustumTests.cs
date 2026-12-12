// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class FrustumTests
{
    private static readonly Camera3D Camera = new(MathF.PI / 2, 1, 100);
    private static readonly Frustum AtOrigin = new(Camera.GetViewProjection(Matrix4x4.Identity, 1));

    [Fact]
    public void SeesABoxInFrontOfTheCamera()
    {
        Assert.True(CanSee(AtOrigin, new Vector3(0, 0, -10), 1));
        Assert.True(CanSee(AtOrigin, new Vector3(8, -8, -10), 1));
        Assert.True(CanSee(AtOrigin, new Vector3(0, 0, -99), 0.5f));
    }

    [Theory]
    [InlineData(-30, 0, -10)]
    [InlineData(30, 0, -10)]
    [InlineData(0, -30, -10)]
    [InlineData(0, 30, -10)]
    [InlineData(0, 0, 10)]
    [InlineData(0, 0, 0)]
    [InlineData(0, 0, -200)]
    public void DoesNotSeeABoxOutsideOfOneOfItsSides(
        float x,
        float y,
        float z)
    {
        Assert.False(CanSee(AtOrigin, new Vector3(x, y, z), 0.5f));
    }

    [Fact]
    public void SeesABoxThatIsPartlyInside()
    {
        Assert.True(CanSee(AtOrigin, new Vector3(-10.5f, 0, -10), 1));
        Assert.False(CanSee(AtOrigin, new Vector3(-13, 0, -10), 1));
        Assert.True(CanSee(AtOrigin, new Vector3(0, 0, -0.5f), 1));
        Assert.True(CanSee(AtOrigin, new Vector3(0, 0, -100.5f), 1));
    }

    [Fact]
    public void SeesABoxThatIsAroundIt()
    {
        Assert.True(AtOrigin.CanSee(new Vector3(-1000), new Vector3(1000)));
        Assert.True(AtOrigin.CanSee(new Vector3(-1000, -0.1f, -1000), new Vector3(1000, 0.1f, 1000)));
    }

    [Fact]
    public void SeesWhatIsInFrontOfACameraThatWasMoved()
    {
        var cameraWorld = Matrix4x4.CreateWorld(new Vector3(100, 0, 0), Vector3.UnitX, Vector3.UnitY);
        var frustum = new Frustum(Camera.GetViewProjection(cameraWorld, 1));
        Assert.True(CanSee(frustum, new Vector3(110, 0, 0), 1));
        Assert.False(CanSee(frustum, new Vector3(90, 0, 0), 1));
        Assert.False(CanSee(frustum, new Vector3(0, 0, -10), 1));
    }

    [Fact]
    public void AWideScreenSeesFurtherToTheSides()
    {
        var wide = new Frustum(Camera.GetViewProjection(Matrix4x4.Identity, 2));
        Assert.False(CanSee(AtOrigin, new Vector3(15, 0, -10), 1));
        Assert.True(CanSee(wide, new Vector3(15, 0, -10), 1));
        Assert.False(CanSee(wide, new Vector3(0, 15, -10), 1));
    }

    [Fact]
    public void WithAModelsWorldItTakesBoxesOfTheModel()
    {
        var viewProjection = Camera.GetViewProjection(Matrix4x4.Identity, 1);
        var turnedAround = Matrix4x4.CreateRotationY(MathF.PI);
        var frustum = new Frustum(turnedAround * viewProjection);
        Assert.True(CanSee(frustum, new Vector3(0, 0, 10), 1));
        Assert.False(CanSee(frustum, new Vector3(0, 0, -10), 1));

        var farToTheRight = Matrix4x4.CreateScale(4) * Matrix4x4.CreateTranslation(50, 0, -10);
        Assert.False(CanSee(new Frustum(farToTheRight * viewProjection), Vector3.Zero, 1));
        var large = Matrix4x4.CreateScale(40) * Matrix4x4.CreateTranslation(50, 0, -10);
        Assert.True(CanSee(new Frustum(large * viewProjection), Vector3.Zero, 1));
    }

    [Fact]
    public void SeesABoxThatIsNotANumber()
    {
        Assert.True(AtOrigin.CanSee(new Vector3(float.NaN), new Vector3(float.NaN)));
        Assert.True(new Frustum(new Matrix4x4(float.NaN, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)).CanSee(-Vector3.One, Vector3.One));
        Assert.True(default(Frustum).CanSee(-Vector3.One, Vector3.One));
    }

    private static bool CanSee(
        Frustum frustum,
        Vector3 center,
        float halfSize)
    {
        return frustum.CanSee(center - new Vector3(halfSize), center + new Vector3(halfSize));
    }
}
