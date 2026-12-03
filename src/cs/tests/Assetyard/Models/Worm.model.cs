// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// An animated character: a body that a chain of bones moves, with a looping Wiggle animation and a Stretch animation
#:package bottlenoselabs.Assetyard.Models3D.Blender@*-*
#:include Palette.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

const int BoneCount = 4;
const float BoneLength = 0.5f;
const float Length = BoneCount * BoneLength;

var model = new Model { FramesPerSecond = 24 };
var skeleton = model.AddSkeleton("Skeleton");
Bone? parent = null;
for (var i = 0; i < BoneCount; i++)
{
    parent = skeleton.AddBone($"Spine{i}", new Vector3(0, 0, i * BoneLength), new Vector3(0, 0, (i + 1) * BoneLength), parent);
}

// Thick in the middle, and rounded at both ends
const int Rings = BoneCount * 4;
var profile = Enumerable.Range(0, Rings + 1).Select(i =>
{
    var fromMiddle = (2f * i / Rings) - 1;
    return (0.2f * MathF.Sqrt(MathF.Max(0.05f, 1 - MathF.Pow(fromMiddle, 4))), Length * i / Rings);
}).ToList();
var body = model.AddMesh("Body", Mesh.CreateRevolved(profile, 10), Palette.Skin);
body.Skeleton = skeleton;

// Each vertex follows the two bones whose middles it's between
for (var vertex = 0; vertex < body.Mesh.Vertices.Count; vertex++)
{
    var position = Math.Clamp((body.Mesh.Vertices[vertex].Z / BoneLength) - 0.5f, 0, BoneCount - 1);
    for (var i = 0; i < BoneCount; i++)
    {
        var weight = 1 - MathF.Abs(position - i);
        if (weight > 0)
        {
            body.SetBoneWeight(skeleton.Bones[i], vertex, weight);
        }
    }
}

var wiggle = model.AddAnimation("Wiggle");
wiggle.Interpolation = Interpolation.Smooth;
for (var step = 0; step <= 6; step++)
{
    for (var i = 0; i < BoneCount; i++)
    {
        var angle = 0.4f * MathF.Sin((MathF.Tau * step / 6) - i);
        wiggle.SetRotation(skeleton.Bones[i], step / 6f, Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle));
    }
}

var stretch = model.AddAnimation("Stretch");
stretch.SetScale(skeleton, 0, Vector3.One);
stretch.SetScale(skeleton, 0.5f, new Vector3(0.8f, 0.8f, 1.5f));
stretch.SetScale(skeleton, 1, Vector3.One);
model.Save();
