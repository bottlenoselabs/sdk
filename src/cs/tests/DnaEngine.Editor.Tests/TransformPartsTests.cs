// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Editor.Tests;

public sealed class TransformPartsTests
{
    [Theory]
    [InlineData(0.3f, 1.2f, -0.7f)]
    [InlineData(-1.4f, -2.9f, 3)]
    [InlineData(0, 0, 0)]
    [InlineData(1.5f, 0.4f, 0)]
    public void AnglesComeBackFromTheRotationTheyMake(
        float pitch,
        float yaw,
        float roll)
    {
        var angles = new Vector3(pitch, yaw, roll);

        var rotation = TransformParts.FromAngles(angles);
        var anglesAgain = TransformParts.ToAngles(rotation);

        AssertSameRotation(rotation, TransformParts.FromAngles(anglesAgain));
        Assert.Equal(pitch, anglesAgain.X, 0.001f);
    }

    [Fact]
    public void AnglesAreFoundWhenTheRotationLooksStraightUp()
    {
        var rotation = TransformParts.FromAngles(new Vector3(MathF.PI / 2, 0.6f, 0.2f));

        var angles = TransformParts.ToAngles(rotation);

        Assert.Equal(0, angles.Z);
        AssertSameRotation(rotation, TransformParts.FromAngles(angles));
    }

    [Fact]
    public void A3DTransformComesApartAndBackTogether()
    {
        var position = new Vector3(1, -2, 3);
        var rotation = TransformParts.FromAngles(new Vector3(0.2f, 0.5f, -0.4f));
        var scale = new Vector3(2, 0.5f, 1);

        var matrix = TransformParts.Compose(position, rotation, scale);
        Assert.True(Matrix4x4.Decompose(matrix, out var scaleAgain, out var rotationAgain, out var positionAgain));

        AssertClose(position, positionAgain);
        AssertClose(scale, scaleAgain);
        AssertSameRotation(rotation, rotationAgain);
    }

    [Theory]
    [InlineData(0.8f, 2, 3)]
    [InlineData(-2.5f, 1, -0.5f)]
    public void A2DTransformComesApartAndBackTogether(
        float angle,
        float scaleX,
        float scaleY)
    {
        var position = new Vector2(4, -5);
        var scale = new Vector2(scaleX, scaleY);

        var matrix = TransformParts.Compose(position, angle, scale);
        TransformParts.Decompose(matrix, out var positionAgain, out var angleAgain, out var scaleAgain);

        Assert.Equal(position, positionAgain);
        Assert.Equal(angle, angleAgain, 0.001f);
        Assert.Equal(scaleX, scaleAgain.X, 0.001f);
        Assert.Equal(scaleY, scaleAgain.Y, 0.001f);
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        Assert.Equal(1, MathF.Abs(Quaternion.Dot(expected, actual)), 0.001f);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(0, Vector3.Distance(expected, actual), 0.001f);
    }
}
