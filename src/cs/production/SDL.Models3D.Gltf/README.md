# bottlenoselabs.SDL.Models3D.Gltf

Load 3D models from `.glb` files (binary glTF), and draw and animate them with the GPU API of [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL). The files can come from any tool that exports glTF. [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks them from Blender files, or from C# scripts that use [bottlenoselabs.Assetyard.Models3D.Blender](https://www.nuget.org/packages/bottlenoselabs.Assetyard.Models3D.Blender).

Load a model by its path in the cooked assets, and draw its parts:

```csharp
using bottlenoselabs.SDL;
using bottlenoselabs.SDL.Models3D.Gltf;

device.TryLoadModel("Models/Crate.glb", out var model);

// The pipeline reads the model's vertices: position, normal, UV, color, joints and weights, as TEXCOORD0 to
// TEXCOORD5 in HLSL. A shader can leave out those it doesn't use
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

## Skeletons and animations

A pose is how one character or object stands at a moment. Create one for each character; they share the model:

```csharp
var pose = model.CreatePose();

// Each frame, before the render pass
pose.TrySetAnimation("Walk", time);                       // The time since it started; it loops, unless isLooping is false
pose.TryBlendAnimation("Run", time, 0.3f);                // Optional: 30% of the way from walking to running
pose.TryUpload(commandBuffer);

// In the render pass, after BindModel
renderPass.BindModelPose(pose);
foreach (var part in model.Parts)
{
    // The pose already has part.Transform, so leave it out. The shader needs part.FirstJoint
    commandBuffer.PushVertexShaderUniformData(new VertexUniforms(worldViewProjection, part.FirstJoint));
    renderPass.DrawModelPart(part);
}
```

`model.Animations` has their names and durations. The vertex shader moves each vertex with up to four joints, which is what glTF calls bones:

```hlsl
// The register comes after those of the vertex shader's textures, if it has any
ByteAddressBuffer Joints : register(t0, space0);

// FirstJoint is the part's, from a uniform
float3x4 LoadJoint(uint index)
{
    uint address = (FirstJoint + index) * 48;
    return float3x4(asfloat(Joints.Load4(address)), asfloat(Joints.Load4(address + 16)), asfloat(Joints.Load4(address + 32)));
}

// In main, with uint4 Joints : TEXCOORD4 and float4 Weights : TEXCOORD5 in the input
float3x4 joint = LoadJoint(input.Joints.x) * input.Weights.x + LoadJoint(input.Joints.y) * input.Weights.y +
                 LoadJoint(input.Joints.z) * input.Weights.z + LoadJoint(input.Joints.w) * input.Weights.w;
float3 position = mul(joint, float4(input.Position, 1.0f));
```

Objects without a skeleton have one joint, themselves, so the same shader draws characters and everything else, animated or not. [Diorama's shader](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/games/Diorama/Assets/Raw/Shaders/Model.vert.hlsl) does this, and moves the normals too.

## Hot reload

With [hot reload](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#hot-reload) on, a model cooked again while the game runs is replaced in the same `GpuModel`, so read `model.Parts` each frame instead of keeping the parts. Poses follow the new model, even when it has other bones. If the new file can't be loaded, the previous model stays in use and the error is logged.

## What isn't loaded

- Textures, morph targets (Blender's shape keys), and more than four bones for a vertex. The rest of the model is loaded, and a warning is logged.
- Files that need glTF extensions, such as compressed meshes (Draco, meshopt), and files with data in separate files. These fail to load, and the reason is logged.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
