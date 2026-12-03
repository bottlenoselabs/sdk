// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     Vertices, and the faces and edges between them. Z is up, as in Blender; the cooked .glb file has Y up, as glTF does.
/// </summary>
public sealed class Mesh
{
    /// <summary>
    ///     Gets the positions of the vertices.
    /// </summary>
    public IList<Vector3> Vertices { get; } = new List<Vector3>();

    /// <summary>
    ///     Gets the faces.
    /// </summary>
    public IList<MeshFace> Faces { get; } = new List<MeshFace>();

    /// <summary>
    ///     Gets the edges that aren't part of a face, as pairs of vertex indices: a skeleton of lines for <see cref="SkinModifier" />.
    /// </summary>
    public IList<(int Start, int End)> Edges { get; } = new List<(int Start, int End)>();

    /// <summary>
    ///     Gets the radius that <see cref="SkinModifier" /> gives the surface around each vertex: either empty, for Blender's own, or one
    ///     for each vertex. The first vertex is the root.
    /// </summary>
    public IList<float> SkinRadii { get; } = new List<float>();

    /// <summary>
    ///     Gets or sets whether light shades the faces as one smooth surface, instead of each face on its own.
    /// </summary>
    public bool IsSmooth { get; set; }

    /// <summary>
    ///     Creates a box around the origin.
    /// </summary>
    public static Mesh CreateBox(Vector3 size)
    {
        var mesh = new Mesh();
        for (var i = 0; i < 8; i++)
        {
            mesh.AddVertex(size * new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f));
        }

        mesh.AddFace(0, 2, 3, 1);
        mesh.AddFace(4, 5, 7, 6);
        mesh.AddFace(0, 1, 5, 4);
        mesh.AddFace(2, 6, 7, 3);
        mesh.AddFace(0, 4, 6, 2);
        mesh.AddFace(1, 3, 7, 5);
        return mesh;
    }

    /// <summary>
    ///     Creates a flat grid around the origin that faces up, such as for terrain: move its vertices up and down.
    /// </summary>
    public static Mesh CreateGrid(Vector2 size, int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);

        var mesh = new Mesh();
        for (var row = 0; row <= rows; row++)
        {
            for (var column = 0; column <= columns; column++)
            {
                mesh.AddVertex(new Vector3(size * new Vector2(((float)column / columns) - 0.5f, ((float)row / rows) - 0.5f), 0));
            }
        }

        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var i = (row * (columns + 1)) + column;
                mesh.AddFace(i, i + 1, i + columns + 2, i + columns + 1);
            }
        }

        return mesh;
    }

    /// <summary>
    ///     Creates a cylinder around the origin, along the Z axis.
    /// </summary>
    public static Mesh CreateCylinder(float radius, float height, int sides)
    {
        return CreateRevolved([(radius, -height / 2), (radius, height / 2)], sides);
    }

    /// <summary>
    ///     Creates a cone around the origin, along the Z axis, with its tip up.
    /// </summary>
    public static Mesh CreateCone(float radius, float height, int sides)
    {
        return CreateRevolved([(radius, -height / 2), (0, height / 2)], sides);
    }

    /// <summary>
    ///     Creates a sphere around the origin from rings around the Z axis, as on a globe.
    /// </summary>
    public static Mesh CreateSphere(float radius, int sides, int rings)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rings, 2);

        var profile = new (float Radius, float Height)[rings + 1];
        for (var i = 0; i <= rings; i++)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI * i / rings);
            profile[i] = (i == 0 || i == rings ? 0 : radius * sin, -radius * cos);
        }

        return CreateRevolved(profile, sides);
    }

    /// <summary>
    ///     Creates a closed shape by turning a profile around the Z axis: a vase, a table leg or a bottle.
    /// </summary>
    /// <param name="profile">
    ///     The radius at each height, from the bottom to the top. A radius of 0 at either end is a tip; any other is closed with a flat
    ///     face.
    /// </param>
    /// <param name="sides">The number of sides around the axis.</param>
    public static Mesh CreateRevolved(IReadOnlyList<(float Radius, float Height)> profile, int sides)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sides, 3);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentOutOfRangeException.ThrowIfLessThan(profile.Count, 2, nameof(profile));

        var mesh = new Mesh();
        var rings = new List<int[]>();
        for (var i = 0; i < profile.Count; i++)
        {
            var (radius, height) = profile[i];
            if (radius <= 0 && i > 0 && i < profile.Count - 1)
            {
                throw new ArgumentException("Only the first and last radius of a profile can be 0", nameof(profile));
            }

            if (radius <= 0)
            {
                rings.Add([mesh.AddVertex(new Vector3(0, 0, height))]);
                continue;
            }

            rings.Add([.. Enumerable.Range(0, sides).Select(side =>
            {
                var (sin, cos) = MathF.SinCos(MathF.Tau * side / sides);
                return mesh.AddVertex(new Vector3(radius * cos, radius * sin, height));
            })]);
        }

        for (var i = 0; i < rings.Count - 1; i++)
        {
            var (low, high) = (rings[i], rings[i + 1]);
            for (var side = 0; side < sides; side++)
            {
                var next = (side + 1) % sides;
                if (low.Length == 1 && high.Length == 1)
                {
                    throw new ArgumentException("A profile needs a radius that isn't 0", nameof(profile));
                }
                else if (low.Length == 1)
                {
                    mesh.AddFace(low[0], high[next], high[side]);
                }
                else if (high.Length == 1)
                {
                    mesh.AddFace(low[side], low[next], high[0]);
                }
                else
                {
                    mesh.AddFace(low[side], low[next], high[next], high[side]);
                }
            }
        }

        if (rings[0].Length > 1)
        {
            mesh.AddFace([.. rings[0].Reverse()]);
        }

        if (rings[^1].Length > 1)
        {
            mesh.AddFace(rings[^1]);
        }

        return mesh;
    }

    /// <summary>
    ///     Creates a sphere around the origin from triangles of about the same size, which suits shapes like rocks and leaves.
    /// </summary>
    /// <param name="radius">The radius.</param>
    /// <param name="subdivisions">How many times each of the 20 triangles is split into 4: 2 gives 320 triangles.</param>
    public static Mesh CreateIcosphere(float radius, int subdivisions)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(subdivisions);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(subdivisions, 7);

        // Three rectangles with the golden ratio, at right angles, have the corners of an icosahedron
        var g = (1 + MathF.Sqrt(5)) / 2;
        List<Vector3> vertices =
        [
            new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0),
            new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g),
            new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1)
        ];
        List<(int A, int B, int C)> triangles =
        [
            (0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
            (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)
        ];
        for (var i = 0; i < subdivisions; i++)
        {
            var middles = new Dictionary<(int Low, int High), int>();
            int GetMiddle(int a, int b)
            {
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (!middles.TryGetValue(key, out var middle))
                {
                    middle = vertices.Count;
                    vertices.Add(Vector3.Normalize(Vector3.Normalize(vertices[a]) + Vector3.Normalize(vertices[b])));
                    middles.Add(key, middle);
                }

                return middle;
            }

            triangles =
            [
                .. triangles.SelectMany(triangle =>
                {
                    var (a, b, c) = triangle;
                    var (ab, bc, ca) = (GetMiddle(a, b), GetMiddle(b, c), GetMiddle(c, a));
                    return new[] { (a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca) };
                })
            ];
        }

        var mesh = new Mesh();
        vertices.ForEach(vertex => mesh.AddVertex(Vector3.Normalize(vertex) * radius));
        triangles.ForEach(triangle => mesh.AddFace(triangle.A, triangle.B, triangle.C));
        return mesh;
    }

    /// <summary>
    ///     Adds a vertex, and returns its index.
    /// </summary>
    public int AddVertex(Vector3 position)
    {
        Vertices.Add(position);
        return Vertices.Count - 1;
    }

    /// <summary>
    ///     Adds a face with the object's first material, from the indices of its vertices, counterclockwise seen from its front.
    /// </summary>
    public void AddFace(params int[] vertices)
    {
        Faces.Add(new MeshFace(vertices));
    }

    /// <summary>
    ///     Adds an edge that isn't part of a face.
    /// </summary>
    public void AddEdge(int start, int end)
    {
        Edges.Add((start, end));
    }

    internal void Write(Utf8JsonWriter json, string objectName, int materialCount)
    {
        void Check(bool isValid, string problem)
        {
            if (!isValid)
            {
                throw new InvalidOperationException($"The mesh of {objectName} {problem}");
            }
        }

        bool IsVertex(int index) => index >= 0 && index < Vertices.Count;

        Check(Vertices.Count > 0, "has no vertices");
        Check(SkinRadii.Count == 0 || SkinRadii.Count == Vertices.Count, $"has {Vertices.Count} vertices but {SkinRadii.Count} skin radii");

        json.WriteStartObject("mesh");
        json.WriteBoolean("smooth", IsSmooth);
        json.WriteStartArray("vertices");
        foreach (var vertex in Vertices)
        {
            Check(float.IsFinite(vertex.X + vertex.Y + vertex.Z), $"has a vertex at {vertex}");
            json.WriteVector(vertex);
        }

        json.WriteEndArray();
        json.WriteStartArray("faces");
        foreach (var face in Faces)
        {
            Check(face.Vertices.Count >= 3, $"has a face with {face.Vertices.Count} vertices");
            Check(face.Vertices.All(IsVertex), $"has a face with vertices {string.Join(", ", face.Vertices)}, but has {Vertices.Count} vertices");
            Check(face.Vertices.Distinct().Count() == face.Vertices.Count, $"has a face with the same vertex twice: {string.Join(", ", face.Vertices)}");
            json.WriteStartArray();
            foreach (var vertex in face.Vertices)
            {
                json.WriteNumberValue(vertex);
            }

            json.WriteEndArray();
        }

        json.WriteEndArray();
        json.WriteStartArray("face_materials");
        foreach (var face in Faces)
        {
            Check(face.Material >= 0 && face.Material < Math.Max(materialCount, 1), $"has a face with material {face.Material}, but its object has {materialCount}");
            json.WriteNumberValue(face.Material);
        }

        json.WriteEndArray();
        json.WriteStartArray("edges");
        foreach (var (start, end) in Edges)
        {
            Check(IsVertex(start) && IsVertex(end) && start != end, $"has an edge from vertex {start} to {end}, but has {Vertices.Count} vertices");
            json.WriteStartArray();
            json.WriteNumberValue(start);
            json.WriteNumberValue(end);
            json.WriteEndArray();
        }

        json.WriteEndArray();
        json.WriteStartArray("skin_radii");
        foreach (var radius in SkinRadii)
        {
            json.WriteNumberValue(radius);
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }
}
