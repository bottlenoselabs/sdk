// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// A textured prop: a box with pixel art and a normal map on each side, and a darker barrel that has the same image around it twice
#:package bottlenoselabs.Assetyard.Models3D.Blender@*-*

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

const string Texture = "../Textures/Crate.png";

var model = new Model();
var box = model.AddMesh("Box", Mesh.CreateBox(Vector3.One), new Material("Planks", Vector3.One)
{
    Texture = Texture,
    NormalTexture = "../Textures/CrateNormal.png",
    NormalStrength = 0.5f,
    IsTextureSharp = true
});
box.Position = new Vector3(0, 0, 0.5f);

var barrelMesh = Mesh.CreateCylinder(0.4f, 1, 16);
barrelMesh.ScaleTexCoords(new Vector2(2, 1));
var barrel = model.AddMesh("Barrel", barrelMesh, new Material("DarkPlanks", new Vector3(0.5f, 0.25f, 0.25f)) { Texture = Texture });
barrel.Position = new Vector3(1.2f, 0, 0.5f);
model.Save();
