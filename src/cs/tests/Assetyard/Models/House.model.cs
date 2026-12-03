// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// A building and the terrain it stands on: walls, a roof, and a hilly grid that's flat under the house
#:package bottlenoselabs.Assetyard.Modeling.Blender@*-*
#:include Palette.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Modeling.Blender;

const float Width = 4;
const float Depth = 3;
const float Height = 2.5f;
const float RoofHeight = 1.4f;
const float Overhang = 0.3f;

var model = new Model();
var walls = model.AddMesh("Walls", Mesh.CreateBox(new Vector3(Width, Depth, Height)), Palette.Plaster);
walls.Position = new Vector3(0, 0, Height / 2);

var (x, y) = ((Width / 2) + Overhang, (Depth / 2) + Overhang);
var roof = new Mesh();
roof.AddVertex(new Vector3(-x, -y, 0));
roof.AddVertex(new Vector3(x, -y, 0));
roof.AddVertex(new Vector3(x, y, 0));
roof.AddVertex(new Vector3(-x, y, 0));
roof.AddVertex(new Vector3(-x, 0, RoofHeight));
roof.AddVertex(new Vector3(x, 0, RoofHeight));
roof.AddFace(0, 1, 5, 4);
roof.AddFace(2, 3, 4, 5);
roof.AddFace(0, 4, 3);
roof.AddFace(1, 2, 5);
roof.AddFace(3, 2, 1, 0);
model.AddMesh("Roof", roof, Palette.Tiles).Position = new Vector3(0, 0, Height);

var ground = Mesh.CreateGrid(new Vector2(20), 40, 40);
for (var i = 0; i < ground.Vertices.Count; i++)
{
    var position = ground.Vertices[i];
    var hill = (1.5f * Noise.Get(position * 0.2f)) + 0.5f;
    var distance = Math.Clamp((position.Length() - 3.5f) / 4, 0, 1);
    ground.Vertices[i] = position with { Z = hill * distance };
}

model.AddMesh("Ground", ground, Palette.Grass);
model.Save();
