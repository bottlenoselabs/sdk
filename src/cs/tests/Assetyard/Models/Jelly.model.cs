// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// A see-through jelly that squashes and leans with shape keys, on a plate with grass that's cut out of a texture
#:package bottlenoselabs.Assetyard.Models3D.Blender@*-*

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

var model = new Model();
var jelly = model.AddMesh("Jelly", Mesh.CreateBox(Vector3.One), new Material("Jelly", new Vector3(0.8f, 0.1f, 0.2f)) { Opacity = 0.5f, Roughness = 0.1f });
jelly.Position = new Vector3(0, 0, 0.5f);
jelly.Mesh.SetColors(position => Vector3.One * (position.Z < 0 ? 0.5f : 1));
// Applied to each of the shapes
jelly.Modifiers.Add(new SubsurfModifier { Levels = 2 });

var squash = jelly.AddShapeKey("Squash", position => new Vector3(position.X * 1.5f, position.Y * 1.5f, ((position.Z + 0.5f) * 0.5f) - 0.5f));
var lean = jelly.AddShapeKey("Lean", position => position + new Vector3(position.Z + 0.5f, 0, 0));
lean.Value = 0.25f;

var wobble = model.AddAnimation("Wobble");
wobble.SetShapeKey(squash, 0, 0);
wobble.SetShapeKey(squash, 0.5f, 1);
wobble.SetShapeKey(squash, 1, 0);
wobble.SetRotation(jelly, 0, Quaternion.Identity);
wobble.SetRotation(jelly, 1, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1));

// Other objects keep their modifiers too
var plate = model.AddMesh("Plate", Mesh.CreateCylinder(1.2f, 0.1f, 16), new Material("Plate", new Vector3(0.8f)));
plate.Modifiers.Add(new BevelModifier { Width = 0.03f });

// Standing up
var grass = new Mesh();
grass.AddVertex(new Vector3(-0.2f, 0, 0));
grass.AddVertex(new Vector3(0.2f, 0, 0));
grass.AddVertex(new Vector3(0.2f, 0, 0.4f));
grass.AddVertex(new Vector3(-0.2f, 0, 0.4f));
grass.AddFace([0, 1, 2, 3], [Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY]);
var blades = new Material("Grass", Vector3.One) { Texture = "../Textures/Grass.png", IsTextureSharp = true, AlphaMode = AlphaMode.Mask, AlphaCutoff = 0.25f };
model.AddMesh("Grass", grass, blades).Position = new Vector3(0, -0.9f, 0.05f);
model.Save();
