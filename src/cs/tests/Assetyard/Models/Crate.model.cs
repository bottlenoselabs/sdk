// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:package bottlenoselabs.Assetyard.Models3D.Blender@*-*
#:include Palette.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

const float Size = 1;

var model = new Model();
var crate = model.AddMesh("Crate", Mesh.CreateBox(new Vector3(Size)), Palette.Wood);
crate.Position = new Vector3(0, 0, Size / 2);
crate.Mesh.SetColors(position => Vector3.One * (position.Z < 0 ? 0.5f : 1));

var cutter = model.AddMesh("Cutter", Mesh.CreateBox(new Vector3(Size * 0.8f)));
cutter.Position = new Vector3(0, 0, Size * 0.7f);
cutter.IsExported = false;

crate.Modifiers.Add(new BooleanModifier { Operation = BooleanOperation.Difference, Object = cutter });
crate.Modifiers.Add(new BevelModifier { Width = 0.02f, Segments = 1 });
model.Save();
