# bottlenoselabs.Assetyard.Models3D.Blender

Describe 3D models in C#. [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) runs the script and cooks the model to a `.glb` file (binary glTF) with [Blender](https://www.blender.org).

`Assets/Raw/Models/Crate.model.cs`, cooked to `Assets/Cooked/Models/Crate.glb`:

```csharp
#:package bottlenoselabs.Assetyard.Models3D.Blender@<version>

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

var model = new Model();
var wood = new Material("Wood", new Vector3(0.45f, 0.26f, 0.12f));
var crate = model.AddMesh("Crate", Mesh.CreateBox(Vector3.One), wood);
crate.Modifiers.Add(new BevelModifier { Width = 0.02f });
model.Save();
```

Use the same version as Assetyard.

- **Meshes:** `Mesh.CreateBox`, `CreateGrid`, `CreateCylinder`, `CreateCone`, `CreateSphere`, `CreateIcosphere` and `CreateRevolved`, or your own with `AddVertex` and `AddFace`. Vertices can be read and changed. `Noise` has smooth randomness for hills and rocks.
- **Textures:** `Material.Texture` is the path of a `.png` or `.jpg` image, relative to the script. Its colors are multiplied with the material's `Color`, so use white (`Vector3.One`) to keep them as they are. Set `IsTextureSharp` for pixel art.
- **Normal maps:** `Material.NormalTexture` is an image of small bumps, and `NormalStrength` is how strong they are. Green is up, as in Blender and OpenGL.
- **Roughness, metal and occlusion:** `RoughnessTexture` and `MetallicTexture` are used instead of the numbers `Roughness` and `Metallic`, and `OcclusionTexture` darkens creases. Use a grayscale image for each, or the same one for all three, with occlusion in red, roughness in green and metal in blue (often called ORM or ARM).
- **Glow:** `Emissive` is the color of the light that a surface gives off, and `EmissiveTexture` is an image to use instead.
- **See-through materials:** `Opacity` below 1 is for glass and water. For leaves and fences, `AlphaMode = AlphaMode.Mask` makes holes where the `Texture` is see-through, and `AlphaMode.Blend` uses its opacity as it is.
- **Vertex colors:** `mesh.SetColors(position => ...)` gives each vertex a color by where it is, such as darker at the bottom. `MeshFace.Colors` has them for each face, so faces can differ in color without a material each. They're multiplied with the material's color and texture.
- **UV maps:** the basic shapes have one. `ScaleTexCoords` repeats the image, and `AddFace` takes texture coordinates for your own faces: (0, 0) is the bottom left of the image, as in Blender. The UV map's name is `UVMap`, for modifiers that ask for one.
- **Modifiers:** a class for each of Blender's modifiers that only needs settings, such as `BevelModifier`, `BooleanModifier`, `MirrorModifier` and `SubsurfModifier`. Settings you don't set keep Blender's value. They're applied when the model is cooked, so a script can't read their result.
- **Skeletons:** `model.AddSkeleton` and `AddBone`, then `MeshObject.Skeleton` and `SetBoneWeight`.
- **Shape keys:** `item.AddShapeKey("Squash", position => ...)` adds another shape that an object can change into. Its modifiers are applied to each shape. In the `.glb` file they're morph targets.
- **Animations:** `model.AddAnimation`, with keyframes for the position, rotation and scale of objects and bones, and for shape keys.

Z is up, as in Blender. The `.glb` file has Y up, as glTF does.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
