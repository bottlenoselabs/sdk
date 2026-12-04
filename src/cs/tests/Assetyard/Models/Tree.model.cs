// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// An organic shape: a trunk and branches from a skeleton of edges, smoothed, with leaves of uneven spheres
#:package bottlenoselabs.Assetyard.Models3D.Blender@*-*
#:include Palette.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

// The same tree every time it's cooked
var random = new Random(7);
var trunk = new Mesh();
var tips = new List<Vector3>();
AddVertex(Vector3.Zero, 0.25f);
Grow(0, Vector3.UnitZ, 1.5f, 0.18f, 2);

var model = new Model();
var trunkObject = model.AddMesh("Trunk", trunk, Palette.Bark);
trunkObject.Modifiers.Add(new SkinModifier());
trunkObject.Modifiers.Add(new SubsurfModifier { Levels = 1 });

foreach (var tip in tips)
{
    var leaves = Mesh.CreateIcosphere(0.5f, 1);
    for (var i = 0; i < leaves.Vertices.Count; i++)
    {
        leaves.Vertices[i] *= 1 + (0.4f * Noise.Get((leaves.Vertices[i] * 2) + tip));
    }

    model.AddMesh($"Leaves{tips.IndexOf(tip)}", leaves, Palette.Leaves).Position = tip;
}

model.Save();

int AddVertex(Vector3 position, float radius)
{
    trunk.SkinRadii.Add(radius);
    return trunk.AddVertex(position);
}

void Grow(
    int parent,
    Vector3 direction,
    float length,
    float radius,
    int depth)
{
    var position = trunk.Vertices[parent] + (direction * length);
    var end = AddVertex(position, radius);
    trunk.AddEdge(parent, end);
    if (depth == 0)
    {
        tips.Add(position);
        return;
    }

    for (var i = 0; i < 3; i++)
    {
        var bend = new Vector3(Between(-1, 1), Between(-1, 1), Between(0, 0.6f));
        Grow(end, Vector3.Normalize(direction + (bend * 0.8f)), length * 0.7f, radius * 0.6f, depth - 1);
    }
}

float Between(float min, float max) => min + (random.NextSingle() * (max - min));
