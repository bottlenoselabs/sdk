// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender.Tests;

public sealed class ModelTests
{
    [Fact]
    public void NamesAreUnique()
    {
        var model = new Model();
        model.AddMesh("A", new Mesh());
        Assert.Throws<ArgumentException>(() => model.AddSkeleton("A"));

        var box = Mesh.CreateBox(Vector3.One);
        model = new Model();
        model.AddMesh("A", box, new Material("Wood", Vector3.One));
        model.AddMesh("B", box, new Material("Wood", Vector3.Zero));
        AssertInvalid(model, "several materials named Wood");
    }

    [Fact]
    public void MeshesAreChecked()
    {
        var model = new Model();
        var item = model.AddMesh("A", new Mesh());
        AssertInvalid(model, "The mesh of A has no vertices");

        item.Mesh.AddVertex(Vector3.Zero);
        item.Mesh.AddFace(0, 1, 2);
        AssertInvalid(model, "has a face with vertices 0, 1, 2, but has 1 vertices");
    }

    [Fact]
    public void TexturesAreChecked()
    {
        var model = new Model();
        var wood = new Material("Wood", Vector3.One) { Texture = "Wood.webp" };
        var item = model.AddMesh("A", Mesh.CreateBox(Vector3.One), wood);
        AssertInvalid(model, "The texture of the material Wood isn't a .png or .jpg file: Wood.webp");

        wood.Texture = "../Wood.PNG";
        wood.NormalTexture = "Bumps.exr";
        AssertInvalid(model, "The normal texture of the material Wood isn't a .png or .jpg file: Bumps.exr");

        wood.NormalTexture = "Bumps.jpg";
        wood.RoughnessTexture = "Rough.tif";
        AssertInvalid(model, "The roughness texture of the material Wood isn't a .png or .jpg file: Rough.tif");

        wood.RoughnessTexture = "Rough.png";
        wood.MetallicTexture = "Metal.png";
        wood.OcclusionTexture = "Occlusion.png";
        wood.EmissiveTexture = "Glow.png";
        wood.Emissive = new Vector3(2, 0, 0);
        AssertInvalid(model, "The emissive color of the material Wood isn't from 0 to 1");

        wood.Emissive = Vector3.UnitX;
        item.Mesh.Faces[2] = item.Mesh.Faces[2] with { TexCoords = [Vector2.Zero] };
        AssertInvalid(model, "has a face with 4 vertices but 1 texture coordinates");

        // Without texture coordinates, a face's are 0
        item.Mesh.Faces[2] = item.Mesh.Faces[2] with { TexCoords = null };
        var json = Write(model);
        var textures = json.GetProperty("materials")[0].EnumerateObject()
            .Where(property => property.Name.EndsWith("texture", StringComparison.Ordinal))
            .Select(property => property.Value.GetString());
        Assert.Equal(["../Wood.PNG", "Bumps.jpg", "Rough.png", "Metal.png", "Occlusion.png", "Glow.png"], textures);
        Assert.Equal(6 * 4 * 2, json.GetProperty("objects")[0].GetProperty("mesh").GetProperty("face_uvs").GetArrayLength());
    }

    [Fact]
    public void ColorsAreChecked()
    {
        var model = new Model();
        var mesh = Mesh.CreateBox(Vector3.One);
        model.AddMesh("A", mesh);
        Assert.Equal(JsonValueKind.Null, GetColors().ValueKind);

        mesh.Faces[2] = mesh.Faces[2] with { Colors = [Vector3.One] };
        AssertInvalid(model, "has a face with 4 vertices but 1 colors");
        foreach (var value in new[] { -0.1f, 1.1f, float.NaN })
        {
            mesh.Faces[2] = mesh.Faces[2] with { Colors = [.. Enumerable.Repeat(new Vector3(0, value, 0), 4)] };
            AssertInvalid(model, "which isn't from 0 to 1");
        }

        // Faces without colors are white, when another has them
        mesh.Faces[2] = mesh.Faces[2] with { Colors = [.. Enumerable.Repeat(new Vector3(0, 0.5f, 0), 4)] };
        var colors = GetColors().EnumerateArray().Select(item => item.GetSingle()).ToList();
        Assert.Equal(6 * 4 * 4, colors.Count);
        Assert.All(colors[..32], value => Assert.Equal(1, value));
        Assert.Equal([0, 0.5f, 0, 1], colors[32..36]);

        JsonElement GetColors() => Write(model).GetProperty("objects")[0].GetProperty("mesh").GetProperty("face_colors");
    }

    [Fact]
    public void MaterialsAreOpaqueUnlessTheyHaveAnOpacity()
    {
        var model = new Model();
        var glass = new Material("Glass", Vector3.One);
        model.AddMesh("A", Mesh.CreateBox(Vector3.One), glass);
        Assert.Equal("OPAQUE", GetAlphaMode());
        glass.Opacity = 0.5f;
        Assert.Equal("BLEND", GetAlphaMode());
        glass.AlphaMode = AlphaMode.Opaque;
        Assert.Equal("OPAQUE", GetAlphaMode());

        glass.AlphaMode = AlphaMode.Mask;
        AssertInvalid(model, "The material Glass has holes where its texture is see-through, but it has no texture");
        glass.Texture = "Leaves.png";
        Assert.Equal("MASK", GetAlphaMode());

        glass.Opacity = 1.5f;
        AssertInvalid(model, "aren't both from 0 to 1");

        string? GetAlphaMode() => Write(model).GetProperty("materials")[0].GetProperty("alpha_mode").GetString();
    }

    [Fact]
    public void ShapeKeysAreChecked()
    {
        var model = new Model();
        var item = model.AddMesh("A", Mesh.CreateBox(Vector3.One));
        var tall = item.AddShapeKey("Tall", position => position * 2);
        Assert.Throws<ArgumentException>(() => item.AddShapeKey("Tall", position => position));
        Assert.Equal(item.Mesh.Vertices.Select(vertex => vertex * 2), tall.Vertices);

        tall.Value = 2;
        AssertInvalid(model, "The value of the shape key Tall of A isn't from 0 to 1");
        tall.Value = 0.5f;
        item.Mesh.AddVertex(Vector3.Zero);
        AssertInvalid(model, "The shape key Tall of A has 8 vertices, but the mesh has 9");
        item.Mesh.Vertices.RemoveAt(8);

        var animation = model.AddAnimation("Grow");
        Assert.Throws<ArgumentOutOfRangeException>(() => animation.SetShapeKey(tall, 0, 1.5f));
        Assert.Throws<ArgumentException>(() => new Model().AddAnimation("Other").SetShapeKey(tall, 0, 1));
        animation.SetShapeKey(tall, 1, 0.25f);
        var json = Write(model);
        Assert.Equal(0.5f, json.GetProperty("objects")[0].GetProperty("shape_keys")[0].GetProperty("value").GetSingle());
        Assert.Equal(
            """{"object":"A","bone":null,"shape_key":"Tall","property":"value","keyframes":[{"time":1,"value":0.25}]}""",
            json.GetProperty("animations")[0].GetProperty("tracks")[0].GetRawText());
    }

    [Fact]
    public void ParentsAreChecked()
    {
        var model = new Model();
        var a = model.AddMesh("A", Mesh.CreateBox(Vector3.One));
        var b = model.AddMesh("B", Mesh.CreateBox(Vector3.One));
        (a.Parent, b.Parent) = (b, a);
        AssertInvalid(model, "around in a circle");

        (a.Parent, b.Parent) = (new Model().AddSkeleton("Other"), null);
        AssertInvalid(model, "in another model");
    }

    [Fact]
    public void BoneWeightsNeedTheBonesSkeleton()
    {
        var model = new Model();
        var skeleton = model.AddSkeleton("Skeleton");
        var bone = skeleton.AddBone("Bone", Vector3.Zero, Vector3.UnitZ);
        var body = model.AddMesh("Body", Mesh.CreateBox(Vector3.One));
        Assert.Throws<ArgumentException>(() => body.SetBoneWeight(bone, 0, 1));

        body.Skeleton = skeleton;
        body.SetBoneWeight(bone, 0, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.SetBoneWeight(bone, 8, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => body.SetBoneWeight(bone, 0, float.NaN));
        var group = Write(model).GetProperty("objects")[1].GetProperty("vertex_groups")[0];
        Assert.Equal("""{"name":"Bone","weights":[[0,1]]}""", group.GetRawText());
    }

    [Fact]
    public void RotationsTakeTheShortWay()
    {
        var model = new Model();
        var item = model.AddMesh("A", Mesh.CreateBox(Vector3.One));
        var animation = model.AddAnimation("Turn");
        // Added out of order, and the second in time is the same rotation as the first, negated
        animation.SetRotation(item, 1, new Quaternion(0, 0, 0, -1));
        animation.SetRotation(item, 0, Quaternion.Identity);
        var keyframes = Write(model).GetProperty("animations")[0].GetProperty("tracks")[0].GetProperty("keyframes");
        Assert.Equal([0, 1], keyframes.EnumerateArray().Select(keyframe => keyframe.GetProperty("time").GetInt32()));
        Assert.All(keyframes.EnumerateArray(), keyframe => Assert.Equal(1, keyframe.GetProperty("value")[0].GetSingle()));
    }

    private static void AssertInvalid(Model model, string message)
    {
        Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => model.Write(Stream.Null)).Message, StringComparison.Ordinal);
    }

    private static JsonElement Write(Model model)
    {
        using var stream = new MemoryStream();
        model.Write(stream);
        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }
}
