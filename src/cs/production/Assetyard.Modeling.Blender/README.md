# bottlenoselabs.Assetyard.Modeling.Blender

Describe 3D models in C#. [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) runs the script and cooks the model to a `.glb` file (binary glTF) with [Blender](https://www.blender.org).

`Assets/Raw/Models/Crate.model.cs`, cooked to `Assets/Cooked/Models/Crate.glb`:

```csharp
#:package bottlenoselabs.Assetyard.Modeling.Blender@<version>

using System.Numerics;
using bottlenoselabs.Assetyard.Modeling.Blender;

var model = new Model();
var wood = new Material("Wood", new Vector3(0.45f, 0.26f, 0.12f));
var crate = model.AddMesh("Crate", Mesh.CreateBox(Vector3.One), wood);
crate.Modifiers.Add(new BevelModifier { Width = 0.02f });
model.Save();
```

Use the same version as Assetyard.

- **Meshes:** `Mesh.CreateBox`, `CreateGrid`, `CreateCylinder`, `CreateCone`, `CreateSphere`, `CreateIcosphere` and `CreateRevolved`, or your own with `AddVertex` and `AddFace`. Vertices can be read and changed. `Noise` has smooth randomness for hills and rocks.
- **Modifiers:** a class for each of Blender's modifiers that only needs settings, such as `BevelModifier`, `BooleanModifier`, `MirrorModifier` and `SubsurfModifier`. Settings you don't set keep Blender's value. They're applied when the model is cooked, so a script can't read their result.
- **Skeletons:** `model.AddSkeleton` and `AddBone`, then `MeshObject.Skeleton` and `SetBoneWeight`.
- **Animations:** `model.AddAnimation`, with keyframes for the position, rotation and scale of objects and bones.

Z is up, as in Blender. The `.glb` file has Y up, as glTF does.

Not yet: textures, UV maps, vertex colors and shape keys. Use a `.blend` file for those; Assetyard cooks it too.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
