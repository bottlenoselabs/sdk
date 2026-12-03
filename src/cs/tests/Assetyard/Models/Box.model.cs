// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Textured props: a box with every kind of texture but glow, a darker barrel that has the same image around it twice, and a lamp that glows
#:package bottlenoselabs.Assetyard.Models3D.Blender@*-*

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

const string Texture = "../Textures/Crate.png";
// Occlusion in red, roughness in green and metal in blue
const string Surface = "../Textures/CrateSurface.png";

var model = new Model();
var box = model.AddMesh("Box", Mesh.CreateBox(Vector3.One), new Material("Planks", Vector3.One)
{
    Texture = Texture,
    NormalTexture = "../Textures/CrateNormal.png",
    NormalStrength = 0.5f,
    OcclusionTexture = Surface,
    RoughnessTexture = Surface,
    MetallicTexture = Surface,
    IsTextureSharp = true
});
box.Position = new Vector3(0, 0, 0.5f);

var barrelMesh = Mesh.CreateCylinder(0.4f, 1, 16);
barrelMesh.ScaleTexCoords(new Vector2(2, 1));
var barrel = model.AddMesh("Barrel", barrelMesh, new Material("DarkPlanks", new Vector3(0.5f, 0.25f, 0.25f)) { Texture = Texture });
barrel.Position = new Vector3(1.2f, 0, 0.5f);

var lamp = model.AddMesh("Lamp", Mesh.CreateBox(new Vector3(0.3f)), new Material("Glow", Vector3.Zero) { EmissiveTexture = "../Textures/WindowGlow.png" });
lamp.Position = new Vector3(0, 0, 1.15f);
var bulb = model.AddMesh("Bulb", Mesh.CreateIcosphere(0.1f, 1), new Material("Bulb", Vector3.Zero) { Emissive = new Vector3(1, 0.5f, 0.25f) });
bulb.Position = new Vector3(1.2f, 0, 1.1f);
model.Save();
