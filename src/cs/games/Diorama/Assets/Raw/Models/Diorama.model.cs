// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// A small round island with a hut, trees and crates. Change something and save it while the game runs
#:project ../../../../../production/Assetyard.Models3D.Blender/Assetyard.Models3D.Blender.csproj

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

var grass = new Material("Grass", new Vector3(0.2f, 0.42f, 0.12f));
var rock = new Material("Rock", new Vector3(0.3f, 0.28f, 0.27f));
var plaster = new Material("Plaster", new Vector3(0.8f, 0.72f, 0.58f));
var tiles = new Material("Tiles", new Vector3(0.5f, 0.13f, 0.08f));
var wood = new Material("Wood", new Vector3(0.4f, 0.22f, 0.1f));
var needles = new Material("Needles", new Vector3(0.06f, 0.25f, 0.12f));
var window = new Material("Window", new Vector3(0.95f, 0.75f, 0.3f)) { Roughness = 0.2f };

var model = new Model();
model.AddMesh("Island", Mesh.CreateRevolved([(0, -2.2f), (1.6f, -1.6f), (3.2f, -0.5f), (3.8f, -0.15f)], 14), rock);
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
model.Save();

void AddToHut(string name, Vector3 size, Vector3 position, Material material)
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
        var layer = model.AddMesh($"Needles{number}_{i}", Mesh.CreateCone(0.7f - (i * 0.17f), 0.8f, 8), needles);
        layer.Parent = trunk;
        layer.Position = new Vector3(0, 0, 0.5f + (i * 0.42f));
    }
}

void AddCrate(Vector3 position, float angle)
{
    var crate = model.AddMesh($"Crate{model.Objects.Count}", Mesh.CreateBox(new Vector3(0.5f)), wood);
    crate.Position = position;
    crate.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
    crate.Modifiers.Add(new BevelModifier { Width = 0.03f });
}
