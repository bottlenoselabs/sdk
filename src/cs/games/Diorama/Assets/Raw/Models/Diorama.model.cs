// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// A small round island with a hut, trees, crates, tufts of grass, a tree under glass, and a flag that waves next to a bouncing ball. Change something and save it while the game runs
#:project ../../../../../production/Assetyard/Assetyard.Models3D.Blender/Assetyard.Models3D.Blender.csproj

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

var grass = new Material("Grass", new Vector3(0.2f, 0.42f, 0.12f));
var rock = new Material("Rock", new Vector3(0.3f, 0.28f, 0.27f));
var plaster = new Material("Plaster", new Vector3(0.8f, 0.72f, 0.58f));
var tiles = new Material("Tiles", new Vector3(0.5f, 0.13f, 0.08f));
var wood = new Material("Wood", new Vector3(0.4f, 0.22f, 0.1f));
var planks = new Material("Planks", Vector3.One)
{
    Texture = "../Textures/Crate.png",
    NormalTexture = "../Textures/CrateNormal.png",
    // Shadows between the planks, and metal nails
    OcclusionTexture = "../Textures/CrateSurface.png",
    RoughnessTexture = "../Textures/CrateSurface.png",
    MetallicTexture = "../Textures/CrateSurface.png",
    IsTextureSharp = true
};
var needles = new Material("Needles", new Vector3(0.06f, 0.25f, 0.12f));
var cloth = new Material("Cloth", new Vector3(0.15f, 0.25f, 0.7f));
var gold = new Material("Gold", new Vector3(0.95f, 0.65f, 0.2f)) { Metallic = 1, Roughness = 0.3f };
// The light is on inside
var window = new Material("Window", new Vector3(0.2f, 0.1f, 0.05f)) { EmissiveTexture = "../Textures/WindowGlow.png", IsTextureSharp = true };

var glass = new Material("Glass", new Vector3(0.6f, 0.8f, 0.85f)) { Opacity = 0.3f, Roughness = 0.05f };
var blades = new Material("Blades", Vector3.One) { Texture = "../Textures/Grass.png", IsTextureSharp = true, AlphaMode = AlphaMode.Mask };

var model = new Model();
var island = Mesh.CreateRevolved([(0, -2.2f), (1.6f, -1.6f), (3.2f, -0.5f), (3.8f, -0.15f)], 14);
island.SetColors(position => Vector3.One * Math.Clamp(1 + (position.Z * 0.35f), 0, 1));
model.AddMesh("Island", island, rock);
model.AddMesh("Grass", Mesh.CreateRevolved([(3.8f, -0.15f), (3.9f, -0.05f), (3.7f, 0)], 14), grass);

var hut = model.AddMesh("Hut", Mesh.CreateBox(new Vector3(1.8f, 1.5f, 1.3f)), plaster);
hut.Position = new Vector3(-0.6f, 0.4f, 0.65f);
hut.Modifiers.Add(new BevelModifier { Width = 0.04f });
var roof = model.AddMesh("Roof", Mesh.CreateCone(1.65f, 1.1f, 4), tiles);
roof.Parent = hut;
roof.Position = new Vector3(0, 0, 1.2f);
roof.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);
AddToHut("Door", new Vector3(0.45f, 0.1f, 0.85f), new Vector3(-0.35f, -0.75f, -0.22f), wood);
AddToHut("Window", new Vector3(0.45f, 0.1f, 0.4f), new Vector3(0.45f, -0.75f, 0.1f), window);

AddTree(new Vector3(1.9f, 1.4f, 0), 1.2f);
AddTree(new Vector3(2.7f, 0.2f, 0), 0.8f);
AddTree(new Vector3(-2.3f, 1.7f, 0), 1);
AddTree(new Vector3(0.9f, 2.7f, 0), 0.9f);

AddCrate(new Vector3(1.2f, -1.3f, 0.25f), 0.3f);
AddCrate(new Vector3(1.8f, -1.1f, 0.25f), -0.2f);
AddCrate(new Vector3(1.5f, -1.2f, 0.75f), 0.7f);

AddTree(new Vector3(2.6f, -1.75f, 0), 0.3f);
var dome = Mesh.CreateSphere(0.42f, 24, 16);
dome.IsSmooth = true;
model.AddMesh("Dome", dome, glass).Position = new Vector3(2.6f, -1.75f, 0.25f);

AddGrass(new Vector3(-2.4f, -1.2f, 0));
AddGrass(new Vector3(-2.7f, -0.2f, 0));
AddGrass(new Vector3(-0.4f, -1.6f, 0));
AddGrass(new Vector3(0.1f, -2.9f, 0));
AddGrass(new Vector3(2.8f, -0.8f, 0));

// What the game plays, in a loop of 2 seconds
var idle = model.AddAnimation("Idle");
idle.Interpolation = Interpolation.Smooth;
AddFlag(new Vector3(0.6f, -2.4f, 0));
AddBall(new Vector3(-1.4f, -2, 0));
model.Save();

void AddToHut(
    string name,
    Vector3 size,
    Vector3 position,
    Material material)
{
    var item = model.AddMesh(name, Mesh.CreateBox(size), material);
    item.Parent = hut;
    item.Position = position;
}

void AddTree(Vector3 position, float size)
{
    var number = model.Objects.Count;
    var trunk = model.AddMesh($"Trunk{number}", Mesh.CreateCylinder(0.1f, 0.6f, 7), wood);
    trunk.Position = position + new Vector3(0, 0, 0.3f * size);
    trunk.Scale = new Vector3(size);
    for (var i = 0; i < 3; i++)
    {
        // Darker at the bottom, where less light gets in
        var cone = Mesh.CreateCone(0.7f - (i * 0.17f), 0.8f, 8);
        cone.SetColors(position => Vector3.One * (position.Z < 0 ? 0.45f : 1));
        var layer = model.AddMesh($"Needles{number}_{i}", cone, needles);
        layer.Parent = trunk;
        layer.Position = new Vector3(0, 0, 0.5f + (i * 0.42f));
    }
}

// Two crossed squares, each with a front on both sides
void AddGrass(Vector3 position)
{
    var mesh = new Mesh();
    foreach (var side in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY })
    {
        var (right, up) = (side * 0.2f, new Vector3(0, 0, 0.4f));
        int[] corners = [mesh.AddVertex(-right), mesh.AddVertex(right), mesh.AddVertex(right + up), mesh.AddVertex(up - right)];
        mesh.AddFace(corners, [Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY]);
    }

    var tuft = model.AddMesh($"Tuft{model.Objects.Count}", mesh, blades);
    tuft.Position = position;
    tuft.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, position.X);
}

void AddCrate(Vector3 position, float angle)
{
    var crate = model.AddMesh($"Crate{model.Objects.Count}", Mesh.CreateBox(new Vector3(0.5f)), planks);
    crate.Position = position;
    crate.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
    crate.Modifiers.Add(new BevelModifier { Width = 0.03f });
}

// A cloth on a pole, that a row of bones moves
void AddFlag(Vector3 position)
{
    const int bones = 5;
    const float boneLength = 0.24f;
    const float length = bones * boneLength;
    var pole = model.AddMesh("Pole", Mesh.CreateCylinder(0.04f, 2, 8), wood);
    pole.Position = position + new Vector3(0, 0, 1);

    var skeleton = model.AddSkeleton("Flag");
    skeleton.Position = position + new Vector3(0, 0, 1.6f);
    Bone? parent = null;
    for (var i = 0; i < bones; i++)
    {
        parent = skeleton.AddBone($"Cloth{i}", new Vector3(i * boneLength, 0, 0), new Vector3((i + 1) * boneLength, 0, 0), parent);
    }

    // Standing up, from the pole to the right
    var mesh = Mesh.CreateGrid(new Vector2(length, 0.7f), bones * 3, 1);
    for (var i = 0; i < mesh.Vertices.Count; i++)
    {
        mesh.Vertices[i] = new Vector3(mesh.Vertices[i].X + (length / 2), 0, mesh.Vertices[i].Y);
    }

    var flag = model.AddMesh("Cloth", mesh, cloth);
    flag.Modifiers.Add(new SolidifyModifier { Thickness = 0.03f });
    flag.Skeleton = skeleton;
    for (var vertex = 0; vertex < mesh.Vertices.Count; vertex++)
    {
        // Each vertex follows the two bones whose middles it's between
        var place = Math.Clamp((mesh.Vertices[vertex].X / boneLength) - 0.5f, 0, bones - 1);
        for (var i = 0; i < bones; i++)
        {
            if (MathF.Abs(place - i) < 1)
            {
                flag.SetBoneWeight(skeleton.Bones[i], vertex, 1 - MathF.Abs(place - i));
            }
        }
    }

    // Two waves in each loop, that move away from the pole. The bones lie along X, with Blender's Z up as their own Z
    for (var step = 0; step <= 16; step++)
    {
        for (var i = 0; i < bones; i++)
        {
            var angle = 0.45f * MathF.Sin((MathF.Tau * step / 8) - (i * 1.2f));
            idle.SetRotation(skeleton.Bones[i], step / 8f, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle));
        }
    }
}

// An object that moves without bones, and gets flatter when it hits the ground
void AddBall(Vector3 position)
{
    var ball = model.AddMesh("Ball", Mesh.CreateIcosphere(0.25f, 2), gold);
    ball.Position = position + new Vector3(0, 0, 0.25f);
    var squash = ball.AddShapeKey("Squash", vertex => new Vector3(vertex.X * 1.3f, vertex.Y * 1.3f, ((vertex.Z + 0.25f) * 0.55f) - 0.25f));

    // Two bounces in each loop. Each starts on the ground, where the ball gets flat and round again, and then goes up and down in an arc.
    // A keyframe for each frame, because smooth ones would slow down before the ground
    const float groundTime = 0.2f;
    for (var frame = 0; frame <= 2 * model.FramesPerSecond; frame++)
    {
        var time = (float)frame / model.FramesPerSecond;
        var bounce = time % 1;
        var air = Math.Max((bounce - groundTime) / (1 - groundTime), 0);
        idle.SetShapeKey(squash, time, bounce < groundTime ? MathF.Sin(MathF.PI * bounce / groundTime) : 0);
        idle.SetPosition(ball, time, ball.Position + new Vector3(0, 0, 0.9f * 4 * air * (1 - air)));
    }
}
