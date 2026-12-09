// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

public sealed class Mesh
{
    public IList<Vector3> Vertices { get; } = new List<Vector3>();

    public IList<MeshFace> Faces { get; } = new List<MeshFace>();

    public IList<(int Start, int End)> Edges { get; } = new List<(int Start, int End)>();

    public IList<float> SkinRadii { get; } = new List<float>();

    public bool IsSmooth { get; set; }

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
        for (var i = 0; i < mesh.Faces.Count; i++)
        {
            var corners = mesh.Faces[i].Vertices.Select(vertex => mesh.Vertices[vertex] / size).ToList();
            var normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[1]);
            var up = MathF.Abs(normal.Z) > 0.5f ? Vector3.UnitY * normal.Z : Vector3.UnitZ;
            var right = Vector3.Cross(up, normal);
            mesh.Faces[i] = mesh.Faces[i] with
            {
                TexCoords = [.. corners.Select(corner => new Vector2(Vector3.Dot(corner, right) + 0.5f, Vector3.Dot(corner, up) + 0.5f))]
            };
        }

        return mesh;
    }

    public static Mesh CreateGrid(
        Vector2 size,
        int columns,
        int rows)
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
                var (left, right) = ((float)column / columns, (column + 1f) / columns);
                var (bottom, top) = ((float)row / rows, (row + 1f) / rows);
                mesh.AddFace([i, i + 1, i + columns + 2, i + columns + 1], [new(left, bottom), new(right, bottom), new(right, top), new(left, top)]);
            }
        }

        return mesh;
    }

    public static Mesh CreateCylinder(
        float radius,
        float height,
        int sides)
    {
        return CreateRevolved([(radius, -height / 2), (radius, height / 2)], sides);
    }

    public static Mesh CreateCone(
        float radius,
        float height,
        int sides)
    {
        return CreateRevolved([(radius, -height / 2), (0, height / 2)], sides);
    }

    public static Mesh CreateSphere(
        float radius,
        int sides,
        int rings)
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

            rings.Add([
                .. Enumerable.Range(0, sides).Select(side =>
                {
                    var (sin, cos) = MathF.SinCos(MathF.Tau * side / sides);
                    return mesh.AddVertex(new Vector3(radius * cos, radius * sin, height));
                })
            ]);
        }

        var distances = new float[profile.Count];
        for (var i = 1; i < profile.Count; i++)
        {
            distances[i] = distances[i - 1] +
                           Vector2.Distance(new Vector2(profile[i - 1].Radius, profile[i - 1].Height), new Vector2(profile[i].Radius, profile[i].Height));
        }

        var length = distances[^1] > 0 ? distances[^1] : 1;
        for (var i = 0; i < rings.Count - 1; i++)
        {
            var (low, high) = (rings[i], rings[i + 1]);
            var (bottom, top) = (distances[i] / length, distances[i + 1] / length);
            for (var side = 0; side < sides; side++)
            {
                var next = (side + 1) % sides;
                var (left, middle, right) = ((float)side / sides, (side + 0.5f) / sides, (side + 1f) / sides);
                if (low.Length == 1 && high.Length == 1)
                {
                    throw new ArgumentException("A profile needs a radius that isn't 0", nameof(profile));
                }
                else if (low.Length == 1)
                {
                    mesh.AddFace([low[0], high[next], high[side]], [new(middle, bottom), new(right, top), new(left, top)]);
                }
                else if (high.Length == 1)
                {
                    mesh.AddFace([low[side], low[next], high[0]], [new(left, bottom), new(right, bottom), new(middle, top)]);
                }
                else
                {
                    mesh.AddFace(
                        [low[side], low[next], high[next], high[side]],
                        [new(left, bottom), new(right, bottom), new(right, top), new(left, top)]);
                }
            }
        }

        if (rings[0].Length > 1)
        {
            mesh.AddFace([.. rings[0].Reverse()], [.. Enumerable.Range(0, sides).Reverse().Select(side => GetEndTexCoord(side, sides, -1))]);
        }

        if (rings[^1].Length > 1)
        {
            mesh.AddFace(rings[^1], [.. Enumerable.Range(0, sides).Select(side => GetEndTexCoord(side, sides, 1))]);
        }

        return mesh;
    }

    public static Mesh CreateIcosphere(float radius, int subdivisions)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(subdivisions);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(subdivisions, 7);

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
        triangles.ForEach(triangle => mesh.AddFace(
            [triangle.A, triangle.B, triangle.C],
            GetGlobeTexCoords(mesh.Vertices[triangle.A], mesh.Vertices[triangle.B], mesh.Vertices[triangle.C])));
        return mesh;
    }

    public int AddVertex(Vector3 position)
    {
        Vertices.Add(position);
        return Vertices.Count - 1;
    }

    public void AddFace(params int[] vertices)
    {
        Faces.Add(new MeshFace(vertices));
    }

    public void AddFace(IReadOnlyList<int> vertices, IReadOnlyList<Vector2> texCoords)
    {
        Faces.Add(new MeshFace(vertices, 0, texCoords));
    }

    public void ScaleTexCoords(Vector2 scale)
    {
        for (var i = 0; i < Faces.Count; i++)
        {
            if (Faces[i].TexCoords is { } texCoords)
            {
                Faces[i] = Faces[i] with { TexCoords = [.. texCoords.Select(texCoord => texCoord * scale)] };
            }
        }
    }

    public void SetColors(Func<Vector3, Vector3> getColor)
    {
        ArgumentNullException.ThrowIfNull(getColor);
        var colors = Vertices.Select(getColor).ToList();
        for (var i = 0; i < Faces.Count; i++)
        {
            Faces[i] = Faces[i] with { Colors = [.. Faces[i].Vertices.Select(vertex => colors[vertex])] };
        }
    }

    public void AddEdge(int start, int end)
    {
        Edges.Add((start, end));
    }

    internal void Write(
        Utf8JsonWriter json,
        string objectName,
        int materialCount)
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
        WriteTexCoords(json, Check);
        WriteColors(json, Check);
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

    private static Vector2 GetEndTexCoord(
        int side,
        int sides,
        int up)
    {
        var (sin, cos) = MathF.SinCos(MathF.Tau * side / sides);
        return (new Vector2(cos, sin * up) / 2) + new Vector2(0.5f);
    }

    private static Vector2[] GetGlobeTexCoords(params Vector3[] corners)
    {
        var result = new Vector2[corners.Length];
        for (var i = 0; i < corners.Length; i++)
        {
            var direction = Vector3.Normalize(corners[i]);
            result[i] = new Vector2(MathF.Atan2(direction.Y, direction.X) / MathF.Tau, (MathF.Asin(Math.Clamp(direction.Z, -1, 1)) / MathF.PI) + 0.5f);
        }

        var right = result.Max(texCoord => texCoord.X);
        for (var i = 0; i < result.Length; i++)
        {
            result[i].X += right - result[i].X > 0.5f ? 1 : 0;
        }

        for (var i = 0; i < result.Length; i++)
        {
            if (new Vector2(corners[i].X, corners[i].Y).Length() < corners[i].Length() * 0.0001f)
            {
                result[i].X = (result[(i + 1) % 3].X + result[(i + 2) % 3].X) / 2;
            }
        }

        return result;
    }

    private void WriteTexCoords(Utf8JsonWriter json, Action<bool, string> check)
    {
        if (Faces.All(face => face.TexCoords == null))
        {
            json.WriteNull("face_uvs");
            return;
        }

        json.WriteStartArray("face_uvs");
        foreach (var face in Faces)
        {
            check(
                face.TexCoords == null || face.TexCoords.Count == face.Vertices.Count,
                $"has a face with {face.Vertices.Count} vertices but {face.TexCoords?.Count} texture coordinates");
            for (var i = 0; i < face.Vertices.Count; i++)
            {
                var texCoord = face.TexCoords?[i] ?? Vector2.Zero;
                check(float.IsFinite(texCoord.X + texCoord.Y), $"has a face with the texture coordinate {texCoord}");
                json.WriteNumberValue(texCoord.X);
                json.WriteNumberValue(texCoord.Y);
            }
        }

        json.WriteEndArray();
    }

    private void WriteColors(Utf8JsonWriter json, Action<bool, string> check)
    {
        if (Faces.All(face => face.Colors == null))
        {
            json.WriteNull("face_colors");
            return;
        }

        json.WriteStartArray("face_colors");
        foreach (var face in Faces)
        {
            check(
                face.Colors == null || face.Colors.Count == face.Vertices.Count,
                $"has a face with {face.Vertices.Count} vertices but {face.Colors?.Count} colors");
            for (var i = 0; i < face.Vertices.Count; i++)
            {
                var color = face.Colors?[i] ?? Vector3.One;
                check(color is { X: >= 0 and <= 1, Y: >= 0 and <= 1, Z: >= 0 and <= 1 }, $"has a face with the color {color}, which isn't from 0 to 1");
                json.WriteNumberValue(color.X);
                json.WriteNumberValue(color.Y);
                json.WriteNumberValue(color.Z);
                json.WriteNumberValue(1);
            }
        }

        json.WriteEndArray();
    }
}
