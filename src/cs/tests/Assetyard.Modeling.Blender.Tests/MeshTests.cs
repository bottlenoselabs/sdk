// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Modeling.Blender.Tests;

public sealed class MeshTests
{
    public static TheoryData<string, float> ClosedShapes => new()
    {
        { "Box", 24 },
        { "Cylinder", 3 * MathF.PI },
        { "Cone", MathF.PI },
        { "Sphere", 4 * MathF.PI / 3 },
        { "Icosphere", 4 * MathF.PI / 3 }
    };

    [Theory]
    [MemberData(nameof(ClosedShapes))]
    public void ShapesAreClosedAndFaceOutward(string shape, float expectedVolume)
    {
        var mesh = shape switch
        {
            "Box" => Mesh.CreateBox(new Vector3(2, 3, 4)),
            "Cylinder" => Mesh.CreateCylinder(1, 3, 64),
            "Cone" => Mesh.CreateCone(1, 3, 64),
            "Sphere" => Mesh.CreateSphere(1, 64, 32),
            _ => Mesh.CreateIcosphere(1, 4)
        };

        // Each edge is in two faces, once in each direction
        var edges = mesh.Faces.SelectMany(face => face.Vertices.Select((vertex, i) => (vertex, face.Vertices[(i + 1) % face.Vertices.Count]))).ToList();
        Assert.Equal(edges.Count, edges.Distinct().Count());
        Assert.All(edges, edge => Assert.Contains((edge.Item2, edge.vertex), edges));

        // Positive only when faces are counterclockwise seen from outside
        var volume = mesh.Faces.Sum(face => Enumerable.Range(1, face.Vertices.Count - 2).Sum(i =>
            Vector3.Dot(mesh.Vertices[face.Vertices[0]], Vector3.Cross(mesh.Vertices[face.Vertices[i]], mesh.Vertices[face.Vertices[i + 1]])) / 6));
        Assert.InRange(volume, expectedVolume * 0.98f, expectedVolume * 1.001f);
    }

    [Fact]
    public void GridsFaceUp()
    {
        var mesh = Mesh.CreateGrid(new Vector2(4, 2), 4, 2);
        Assert.Equal(15, mesh.Vertices.Count);
        Assert.Equal(8, mesh.Faces.Count);
        Assert.Equal(new Vector3(-2, -1, 0), mesh.Vertices[0]);
        Assert.All(mesh.Faces, face =>
        {
            var (a, b, c) = (mesh.Vertices[face.Vertices[0]], mesh.Vertices[face.Vertices[1]], mesh.Vertices[face.Vertices[2]]);
            Assert.Equal(Vector3.UnitZ, Vector3.Cross(b - a, c - b));
        });
    }

    [Fact]
    public void NoiseIsSmoothAndWithinRange()
    {
        var previous = Noise.Get(new Vector3(-5, 0.3f, 0.7f));
        var (min, max) = (0f, 0f);
        for (var x = -5f; x < 50; x += 0.01f)
        {
            var value = Noise.Get(new Vector3(x, 0.3f, 0.7f));
            Assert.InRange(value - previous, -0.05f, 0.05f);
            (min, max, previous) = (Math.Min(min, value), Math.Max(max, value), value);
        }

        Assert.InRange(min, -1.1f, -0.3f);
        Assert.InRange(max, 0.3f, 1.1f);
    }
}
