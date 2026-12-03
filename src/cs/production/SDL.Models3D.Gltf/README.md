# bottlenoselabs.SDL.Models3D.Gltf

Load 3D models from `.glb` files (binary glTF), and draw them with the GPU API of [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL). The files can come from any tool that exports glTF. [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks them from Blender files, or from C# scripts that use [bottlenoselabs.Assetyard.Models3D.Blender](https://www.nuget.org/packages/bottlenoselabs.Assetyard.Models3D.Blender).

Load a model by its path in the cooked assets, and draw its parts:

```csharp
using bottlenoselabs.SDL;
using bottlenoselabs.SDL.Models3D.Gltf;

device.TryLoadModel("Models/Crate.glb", out var model);

// The pipeline reads the model's vertices: position, normal, UV and color, as TEXCOORD0 to TEXCOORD3 in HLSL
pipelineOptions.SetVertexAttributes<GpuModelVertex>();
pipelineOptions.SetVertexBufferDescription<GpuModelVertex>();
pipelineOptions.RasterizerState.FrontFace = GpuGraphicsPipelineFrontFace.CounterClockwise;

// Each frame
renderPass.BindPipeline(pipeline);
renderPass.BindModel(model);
foreach (var part in model.Parts)
{
    // Your own uniforms, for example from part.Transform and part.Material.BaseColor
    commandBuffer.PushVertexShaderUniformData(new VertexUniforms(part.Transform * viewProjection));
    renderPass.DrawModelPart(part);
}
```

A part is one material of one object in the model. The shaders and the lighting are yours. Y is up, as in glTF.

## Hot reload

With [hot reload](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#hot-reload) on, a model cooked again while the game runs is replaced in the same `GpuModel`, so read `model.Parts` each frame instead of keeping the parts. If the new file can't be loaded, the previous model stays in use and the error is logged.

## What isn't loaded

- Textures, skeletons and animations. A model that has them is drawn at rest, in its materials' plain colors, and a warning is logged.
- Files that need glTF extensions, such as compressed meshes (Draco, meshopt), and files with data in separate files. These fail to load, and the reason is logged.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
