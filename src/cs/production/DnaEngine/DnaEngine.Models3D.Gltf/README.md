# DnaEngine.Models3D.Gltf

Load 3D models from `.glb` files (binary glTF), and draw and animate them with DNA Engine's GPU API, in the `bottlenoselabs.DnaEngine.Models3D.Gltf` namespace. It's in the [bottlenoselabs.DnaEngine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine) package, which games that use `bottlenoselabs.Sdk.GameApp` already have. The files can come from any tool that exports glTF. [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks them from Blender files, or from C# scripts that use [bottlenoselabs.Assetyard.Models3D.Blender](https://www.nuget.org/packages/bottlenoselabs.Assetyard.Models3D.Blender).

Load a model by its path in the cooked assets, and give it to an [entity](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#entities) with a transform. `ModelRenderer` draws every such entity, from a camera that's an entity too, lit by the lights that are entities:

```csharp
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

// In OnStart
var modelsResult = ModelRenderer.Create(device, window.Swapchain!.TextureFormat, device.SupportedDepthStencilTargetFormat);
if (!modelsResult.TryGetValue(out _models) || !device.LoadModel("Models/Crate.glb").TryGetValue(out var crate))
{
    return;
}

_ = World.Create(new Transform3D(Matrix4x4.CreateTranslation(2, 0, 0)), crate);
var cameraWorld = Matrix4x4.CreateWorld(new Vector3(0, 2, 8), -Vector3.UnitZ, Vector3.UnitY);
_camera = World.Create(new Transform3D(cameraWorld), new Camera3D());
var sunWorld = Matrix4x4.CreateWorld(Vector3.Zero, Vector3.Normalize(new Vector3(-0.5f, -0.8f, -0.6f)), Vector3.UnitY);
_ = World.Create(new Transform3D(sunWorld), new DirectionalLight(Rgba32F.White, Intensity: 1.5f));

// In OnDraw
_models.Add(World);                                       // Every entity with a transform and a model or a light
_ = _models.Upload(commandBuffer);                        // Before the render pass
// In a render pass that clears a depth texture
_models.Draw(renderPass, target, World.Get<Camera3D>(_camera), World.Get<WorldTransform3D>(_camera).Matrix);
```

- An entity shows a model when it has a `Transform3D` and a `GpuModel`, or a `GpuModelPose` to show it posed (see below). Its children move with it.
- `Camera3D` has the camera's vertical field of view in radians, and how near and far it sees. It looks along -Z of its transform, as `Matrix4x4.CreateWorld` places it.
- The renderer lights models with the world's [lights](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#lights): every `DirectionalLight`, `PointLight` and `SpotLight` that has a transform, and the `SkyLight` singleton for the light from all around. A world without a `SkyLight` has a blue sky over brown ground, and that's all of the light when there are no lights. Lights have no shadows yet.
- It draws see-through parts after the others, skips the [parts that the camera can't see](#culling), unless `IsCulling` is false, and draws each part at its [level of detail](#levels-of-detail), unless `IsUsingLevelsOfDetail` is false. `DrawnPartCount` and `DrawnTriangleCount` say how many parts and triangles the last `Draw` drew. Its shader is [`Model.shader.cs`](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/Assets/Raw/Shaders/Model.shader.cs), and uses all of a material's textures.
- Without entities, add each model with where it is: `_models.Add(model, world)`, or `_models.Add(pose, world)`. Lights too: `_models.Add(new PointLight(), world)`, and set `_models.SkyLight` for the light from all around.
- Drawing makes no garbage. Dispose the renderer before the device.

`LoadModel` gives a [result](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#results): the model, or an error that says why when the file is missing or damaged. To load it without holding up frames, use `LoadModelAsJob`, as [Loading as a job](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#loading-as-a-job) shows.

A `GpuModel` is a handle, an index and a version like an [entity](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#entities), so a component can hold one. Its parts, materials and animations are structs. `model.Unload()` frees it, with its poses. After that, the handle doesn't work: `IsLoaded` is false, its parts and animations are empty, and using it fails a check. Destroy the entities that show it first.

## Your own shaders

To draw with your own shaders and lighting, bind the model and draw its parts:

```csharp
// The pipeline reads the model's vertices: position, normal, UV, color, joints, weights and morph vertex, as
// TEXCOORD0 to TEXCOORD6 in HLSL. A shader can leave out those it doesn't use
pipelineOptions.SetVertexAttributes<GpuModelVertex>();
pipelineOptions.SetVertexBufferDescription<GpuModelVertex>();
pipelineOptions.RasterizerState.FrontFace = GpuGraphicsPipelineFrontFace.CounterClockwise;

// Each frame
renderPass.BindPipeline(pipeline);
renderPass.BindModel(model);
foreach (ref readonly var part in model.Parts)
{
    // Your own uniforms, for example from part.Transform and part.Material.BaseColor
    commandBuffer.PushVertexShaderUniformData(new VertexUniforms(part.Transform * viewProjection));
    renderPass.DrawModelPart(part);
}
```

A part is one material of one object in the model. Y is up, as in glTF. The rest of this page is for your own shaders too, except where it says otherwise.

## Materials and textures

`part.Material` has the values and textures of glTF's materials: base color, metallic and roughness, emissive, normal map and occlusion. Use those your shader needs:

```csharp
renderPass.BindModelTexture(part.Material.BaseColorTexture, 0);
```

```hlsl
Texture2D BaseColorTexture : register(t0, space2);
SamplerState BaseColorSampler : register(s0, space2);

// In main. BaseColor is the material's, from a uniform, and color is the vertex's
float4 baseColor = BaseColor * color * BaseColorTexture.Sample(BaseColorSampler, texCoord);
```

- Every material has every texture. Where the model has none, it's a plain one that changes nothing, so one shader can draw all materials.
- Textures have mipmaps, and repeat and filter as set in the file: in Blender, the image's Linear or Closest.
- Base color and emissive textures have an sRGB format, so shaders read them as linear, like the material's values.
- Assetyard compresses a model's textures, except those that a material shows sharp. A normal map is then BC5, which has no blue: work out Z from X and Y, as `sqrt(saturate(1 - dot(xy, xy)))`, which also works for one that isn't compressed.
- `Material.AlphaMode` says whether the opacity cuts holes (use `discard` below `AlphaCutoff`), blends, or means nothing.
- Vertices have no tangents. A shader that uses normal maps can get them from `ddx` and `ddy` of the position and UV, as [`ModelRenderer`'s shader](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/Assets/Raw/Shaders/Model.shader.cs) does.

## Skeletons and animations

A pose is how one character or object stands at a moment. Create one for each character; they share the model:

```csharp
var pose = model.CreatePose();
model.TryGetAnimation("Walk", out var walk);              // Find them by name once, and keep what you found
model.TryGetAnimation("Run", out var run);

// Each frame, before the render pass
pose.SetAnimation(walk, time);                            // The time since it started; it loops, unless isLooping is false
pose.BlendAnimation(run, time, 0.3f);                     // Optional: 30% of the way from walking to running

// With your own shaders, copy it to the GPU, and bind it in the render pass after BindModel
_ = pose.Upload(commandBuffer);
renderPass.BindModelPose(pose);
foreach (ref readonly var part in model.Parts)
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

Objects without a skeleton have one joint, themselves, so the same shader draws characters and everything else, animated or not. [`ModelRenderer`'s shader](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/Assets/Raw/Shaders/Model.shader.cs) does this, and moves the normals too.

`ModelRenderer` draws an entity that has a pose with that pose, and uploads it. A [system](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#entities) can set poses on all cores:

```csharp
record struct Animator(GpuModelAnimation Animation, TimeSpan Time);

partial struct AnimateSystem : ISystem
{
    public void Execute(ref Animator animator, in GpuModelPose pose, in FrameTime time)
    {
        animator.Time += time.DeltaTime;
        pose.SetAnimation(animator.Animation, animator.Time);
    }
}

// In OnStart
_ = World.Create(new Transform3D(), model.CreatePose(), new Animator(walk, TimeSpan.Zero));
World.AddSystem(new AnimateSystem());
```

Give each entity its own pose: two jobs that set the same pose at once mix up their work. The systems are done by `OnDraw`, where `Upload` copies the poses to the GPU. Setting a pose makes no garbage. Destroying an entity doesn't destroy its pose: call `pose.Destroy()` first, or unload the model.

## Morph targets

Morph targets, which Blender calls shape keys, are other shapes that an object can change into, such as a smile. A pose has those too. Animations that have them play with `SetAnimation`, and the game can also set them itself. `model.MorphTargets` has their names:

```csharp
model.TryGetMorphTarget("Smile", out var smile);          // Once, like an animation
pose.SetMorphTarget(smile, 0.5f);                         // After SetAnimation, which sets all of them

// In the render pass, after BindModelPose. The shader also needs part.FirstMorphVertex
renderPass.BindModelMorphTargets(pose);
```

The pose adds them up, so the vertex shader only adds one offset, before it moves the vertex with the joints:

```hlsl
ByteAddressBuffer MorphOffsets : register(t1, space0);

// In main, with uint MorphVertex : TEXCOORD6 in the input. FirstMorphVertex is the part's, from a uniform
uint address = (FirstMorphVertex + input.MorphVertex) * 24;
input.Position += asfloat(MorphOffsets.Load3(address));
input.Normal += asfloat(MorphOffsets.Load3(address + 12));
```

Objects without morph targets have an offset of 0, so the same shader draws them too. Without a pose, a model is drawn without its morph targets.

## Levels of detail

Assetyard makes levels of detail for the parts of a model that have many triangles: fewer triangles, over the same vertices, to draw a part with when it's far away. `part.LevelsOfDetail` has them, from the part's own triangles to the coarsest, each with about half the triangles of the one before, and how far each one's triangles are from the part's own, at most. Draw the coarsest whose error is less than a pixel on the screen in place of the part:

```csharp
// Where the model is in the world, where the camera is, its vertical field of view in radians, and the height of the screen in pixels
var levelOfDetail = part.GetLevelOfDetail(world, cameraPosition, fieldOfView, screenHeight);
renderPass.DrawModelPart(levelOfDetail);
```

It looks the same, with fewer triangles. The uniforms, the pose and the morph targets are the part's, as without levels of detail. A part that has none, such as one with few triangles, only has its own triangles, so the same code draws every part. For another kind of camera, give `GetLevelOfDetail` the largest error that doesn't show, in the units of the model; `GpuModelLevelOfDetail.GetPixelSize` is the size of a pixel at a distance from a perspective camera.

## Culling

`ModelRenderer` doesn't draw the parts that the camera can't see: those whose box is outside of the camera's [`Frustum`](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#entities). It looks the same, with fewer draw calls. With your own shaders, ask a frustum about each part:

```csharp
var frustum = new Frustum(world * viewProjection);                    // Where the model is in the world, then the camera
for (var i = 0; i < model.Parts.Length; i++)
{
    pose.GetPartBounds(i, out var boundsMin, out var boundsMax);      // Without a pose: the part's BoundsMin and BoundsMax
    if (frustum.CanSee(boundsMin, boundsMax))
    {
        // Draw model.Parts[i]
    }
}
```

`part.BoundsMin` and `part.BoundsMax` are the box around a part as the model was made, in the model's space, and a pose at rest gives the same. A pose that an animation or a morph target changed gives a box that follows it. When a model loads, each bone of a part gets a box around the vertices that it moves. The part's box is around those boxes, each where its bone is now, and larger by how far the morph targets move vertices at their weights. A part is always in its box, whatever the pose: one from an animation, a blend of some, or weights below 0 and above 1. The box can be a little larger than the part, so a part just outside of the view may still be drawn.

What it doesn't do yet:

- It skips draw calls, not poses: `Upload` works out and uploads the pose of a model that the camera doesn't see.
- A part behind another part is drawn.
- A part's level of detail is from its box at rest, also when its pose moved it.

## Hot reload

With [hot reload](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#hot-reload) on, a model cooked again while the game runs is replaced in the same `GpuModel`, so read `model.Parts` each frame instead of keeping the parts. Poses follow the new model, even when it has other bones. An animation or a morph target that you found keeps its place in the list, so find them again if the file's have changed. If the new file can't be loaded, the previous model stays in use and the error is logged.

## What isn't loaded

- More than four bones for a vertex, and morph targets that change colors or UVs.
- Textures that aren't PNG or JPEG, that use a second UV map, or that their material moves or scales (Blender's Mapping node).

The rest of such a model is loaded, and a warning is logged. These fail to load, and the reason is logged:

- Files that need glTF extensions other than those Assetyard's models need, such as meshes compressed with Draco, and files with data or images in separate files. Assetyard's models need its compressed textures (`DNAENGINE_texture`), and meshes and animations compressed with meshoptimizer (`KHR_meshopt_compression` and `KHR_mesh_quantization`); files from other tools can also have its older version, `EXT_meshopt_compression`.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
