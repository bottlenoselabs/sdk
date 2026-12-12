# bottlenoselabs.Assetyard.Shaders

Write shaders for [SDL](https://github.com/libsdl-org/SDL)'s GPU API in C#. [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) translates them to HLSL, and cooks them for Vulkan, Metal and Direct3D 12.

**This is an experiment.** It has what simple shaders need. What isn't there yet, such as 3D textures, can be in [HLSL](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/Assetyard/Assetyard.Tool/README.md#shaders), which is cooked to the same `.shader` files.

`Assets/Raw/Shaders/Glow.shader.cs` is cooked to `Assets/Cooked/Shaders/Glow.shader`:

```csharp
#:package bottlenoselabs.Assetyard.Shaders@<version>
#:property OutputType=Library
#:include ../../../GlowUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

public sealed class GlowShader([FragmentUniforms] GlowUniforms uniforms) : Shader
{
    public struct Varyings
    {
        public Vector2 TexCoord;
        [Position] public Vector4 Position;
    }

    // One triangle that covers the whole window: two of its corners are outside of it
    public Varyings VertexMain([VertexId] uint id)
    {
        var texCoord = Vector2.Zero;
        if (id == 1)
        {
            texCoord.X = 2;
        }
        else if (id == 2)
        {
            texCoord.Y = 2;
        }

        var topLeft = new Vector2(-1, 1);
        var bottomRight = new Vector2(1, -1);
        var topLeftToBottomRight = bottomRight - topLeft;
        var position = topLeft + (texCoord * topLeftToBottomRight);

        Varyings output;
        output.TexCoord = texCoord;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var distance = Distance(input.TexCoord, uniforms.Center);
        var glow = Saturate(1 - distance);
        var color = uniforms.Color * glow;
        return new Vector4(color, 1);
    }
}
```

`GlowUniforms.cs` is part of the game too, so both have the same struct:

```csharp
using System.Numerics;

public record struct GlowUniforms(
    Vector3 Color,
    float Time,
    Vector2 Center);
```

```csharp
commandBuffer.PushFragmentShaderUniformData(new GlowUniforms(color, time, center));
```

## Textures

A `Texture2D` in the constructor is a texture with its sampler:

```csharp
public sealed class SpriteShader([FragmentUniforms] Vector4 tint, Texture2D image) : Shader
{
    // ...

    public Vector4 FragmentMain(Varyings input)
    {
        return tint * image.Sample(input.TexCoord);
    }
}
```

The first texture is in slot 0, the next one in slot 1, and so on. Uniforms don't count:

```csharp
renderPass.BindFragmentSampler(texture, sampler, slotIndex: 0);
```

- `FragmentMain` and the functions it calls can use textures, and so can [compute shaders](#textures-in-compute-shaders). `VertexMain` can't.
- `image.SampleLevel(texCoord, level)` reads a mipmap that the shader chooses: 0 is the full size.
- Functions can have `Texture2D` parameters. A texture can't be in a variable or a struct, or be chosen with `? :`: sample both, and choose a color.
- The game's sampler decides whether pixels are mixed, and what's outside of the texture.

In a test, give the shader a texture with pixels of your own. `IsLinear` and `IsClamped` do what the game's sampler does:

```csharp
var image = new Texture2D(2, 1, [Vector4.Zero, Vector4.One]) { IsLinear = true };
var color = new SpriteShader(Vector4.One, image).FragmentMain(new SpriteShader.Varyings { TexCoord = new Vector2(0.5f) });
```

### Texture arrays and cubes

A `Texture2DArray` has several textures of the same size, and the shader chooses one. A `TextureCube` has the six sides of a cube, such as the sky, and the shader reads what's in a direction from its center:

```csharp
public sealed class WorldShader(Texture2DArray grounds, TextureCube sky) : Shader
{
    // ...

    public Vector4 FragmentMain(Varyings input)
    {
        var groundColor = grounds.Sample(input.TexCoord, input.GroundIndex);
        var skyColor = sky.Sample(input.ReflectionDirection);
        return Lerp(groundColor, skyColor, input.Wetness);
    }
}
```

- They're bound as a `Texture2D` is, and all of them share their slots. Here, `grounds` is in slot 0 and `sky` in slot 1.
- Create the textures with `GpuTextureType.TwoDimensionalArray` or `GpuTextureType.Cube`. For a cube, the layers are its sides: positive X, negative X, positive Y, negative Y, positive Z and negative Z.
- In a test, give them textures: `new Texture2DArray(grass, sand)`. A `TextureCube` takes the six sides in the same order.

### Textures without a sampler

A `StorageTexture2D` gives the shader single pixels, by their position. Nothing is mixed, so it's for data in a texture, or to mix pixels in a way of your own:

```csharp
public sealed class PixelShader([FragmentUniforms] Vector2 imageSize, StorageTexture2D image) : Shader
{
    // ...

    public Vector4 FragmentMain(Varyings input)
    {
        var position = input.TexCoord * imageSize;
        return image.Read(new UInt2((uint)position.X, (uint)position.Y));
    }
}
```

```csharp
renderPass.BindFragmentStorageTexture(texture, slotIndex: 0);
```

- They have their own slots, from 0: textures with a sampler don't count.
- Create the texture with `GpuTextureUsages.GraphicsStorageRead`, or `ComputeStorageRead` for a [compute shader](#textures-in-compute-shaders), where `computePass.BindStorageTexture` binds it. SDL doesn't allow `GraphicsStorageRead` together with `Sampler`.
- What's outside of the texture isn't defined on the GPU, so keep the position inside. In a test, it's an exception.
- In a test, give the shader pixels: `new StorageTexture2D(2, 1, [Vector4.Zero, Vector4.One])`.

## Storage buffers

A `StorageBuffer<T>` in the constructor is a list that the game fills, such as the joints of a character. It can be much longer than what fits in uniforms:

```csharp
public sealed class CrowdShader(StorageBuffer<Person> people) : Shader
{
    // ...

    public Varyings VertexMain([VertexId] uint id)
    {
        var person = people[id / 6];
        // ...
    }
}
```

A storage buffer belongs to the stage that uses it: `VertexMain` and the functions it calls, or `FragmentMain` and its functions, such as for the lights of a scene. Each stage counts its own: its first storage buffer is in slot 0, its next one in slot 1, and so on. Uniforms and textures don't count. Create the buffer with `GpuDataBufferUsages.GraphicsStorageRead`, and bind it for its stage:

```csharp
renderPass.BindVertexStorageBuffer(people, slotIndex: 0);
renderPass.BindFragmentStorageBuffer(lights, slotIndex: 0);
```

- A storage buffer is for one stage. For both stages to read the same list, give the shader two parameters, and bind the buffer for each stage.
- Only [compute shaders](#compute-shaders) can change them.
- Items are numbers, vectors, matrices, or structs of those, also with structs in them. They have the same bytes as in C#, so unlike uniforms, they need no `float` to fill a gap.
- Functions can have `StorageBuffer<T>` parameters. As with textures, one can't be in a variable or a struct.
- An index outside of the buffer isn't checked on the GPU.

In a test, give the shader a list: `new StorageBuffer<Person>([new Person(...), new Person(...)])`.

## Compute shaders

A compute shader calculates on the GPU without drawing, such as where thousands of particles go. It has a `ComputeMain`, and is in a file of its own:

```csharp
public sealed class ParticlesShader(
    [ComputeUniforms] ParticleUniforms uniforms,
    StorageBuffer<Vector3> winds,
    WritableStorageBuffer<Particle> particles) : Shader
{
    [ThreadsPerGroup(ParticleUniforms.ThreadsPerGroup)]
    public void ComputeMain([ThreadId] uint id)
    {
        if (id >= uniforms.ParticleCount)
        {
            return;
        }

        var particle = particles[id];
        var wind = winds[particle.WindIndex];
        particle.Velocity += wind * uniforms.DeltaTime;
        particle.Position += particle.Velocity * uniforms.DeltaTime;
        particles[id] = particle;
    }
}
```

The GPU runs `ComputeMain` many times at once, each in a thread with its own `id`, from 0. The game starts groups of threads, so there can be a few more threads than particles: the `if` is for those. 64 threads per group is right for most shaders. `ThreadsPerGroup` is a constant in `ParticleUniforms.cs`, which the game has too:

```csharp
if (!device.LoadComputeShader("Shaders/Particles").TryGetValue(out var shader))
{
    return;
}

commandBuffer.PushComputeShaderUniformData(new ParticleUniforms(particleCount, deltaTime));
var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
{
    DataBufferWriteBindings = [new() { Buffer = particles }]
});
computePass.BindShader(shader);
computePass.BindStorageBuffer(winds, slotIndex: 0);
var groupCount = (particleCount + ParticleUniforms.ThreadsPerGroup - 1) / ParticleUniforms.ThreadsPerGroup;
computePass.Dispatch(groupCount, 1, 1);
computePass.End();
```

- Those that the shader only reads, and those that it changes, each have their own slots, from 0.
- Create a `WritableStorageBuffer<T>` with `GpuDataBufferUsages.ComputeStorageWrite`, and a `StorageBuffer<T>` with `ComputeStorageRead`. Add `GraphicsStorageRead` to draw with the same buffer.
- Threads run in any order. Each should only change items of its own, and not read those that others change. There's no way yet to add up a total with all threads, or to have them wait for each other.
- Change an item as a whole: get it, change the copy, and set it.
- Use all of the uniforms, textures and storage buffers, or put the unused ones last of their kind. Metal can't have others, and Assetyard says so. Only a `WritableStorageBuffer<T>` can be unused anywhere.

In a test, call `ComputeMain` for each `id`, and then look at what's in the buffer:

```csharp
var particles = new WritableStorageBuffer<Particle>([new Particle(...)]);
new ParticlesShader(uniforms, winds, particles).ComputeMain(0);
Assert.Equal(expectedPosition, particles[0].Position);
```

### Textures in compute shaders

A compute shader can read a `Texture2D`, and write a `WritableTexture2D`, such as for an effect over the whole picture. It has a thread for each pixel then, in groups of 8 by 8, and the `id` is a `UInt2`:

```csharp
public sealed class GrayShader(
    [ComputeUniforms] GrayUniforms uniforms,
    Texture2D image,
    WritableTexture2D result) : Shader
{
    [ThreadsPerGroup(GrayUniforms.ThreadsPerSide, GrayUniforms.ThreadsPerSide)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        if (id.X >= uniforms.Size.X || id.Y >= uniforms.Size.Y)
        {
            return;
        }

        var pixelCenter = new Vector2(id.X, id.Y) + new Vector2(0.5f);
        var color = image.SampleLevel(pixelCenter / uniforms.Size, 0);
        var brightness = Vector3.Dot(color.XYZ, new Vector3(0.2126f, 0.7152f, 0.0722f));
        result.Write(id, new Vector4(new Vector3(brightness), color.W));
    }
}
```

```csharp
commandBuffer.PushComputeShaderUniformData(new GrayUniforms(new Vector2(width, height)));
var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
{
    TextureWriteBindings = [new() { Texture = result }]
});
computePass.BindShader(shader);
computePass.BindSampler(image, sampler, slotIndex: 0);
const int threads = GrayUniforms.ThreadsPerSide;
computePass.Dispatch((width + threads - 1) / threads, (height + threads - 1) / threads, 1);
computePass.End();
```

- Create a `WritableTexture2D` with `GpuTextureUsages.ComputeStorageWrite`, and add `Sampler` to draw it or read it in another shader. `R8G8B8A8_UNORM` and `R16G16B16A16_FLOAT` work on all GPUs, and other formats only on some.
- A shader can't read what it writes to a `WritableTexture2D`. To change a picture in steps, use two textures: read one and write the other, and swap them for the next step.
- There's no `Sample` in compute shaders, because GPUs can't choose the mipmap there. Use `SampleLevel`.

In a test, look at the pixels after calling `ComputeMain` for each:

```csharp
var result = new WritableTexture2D(2, 1);
new GrayShader(uniforms, image, result).ComputeMain(new UInt2(1, 0));
Assert.Equal(expectedColor, result.GetPixel(new UInt2(1, 0)));
```

## Vertices

`VertexMain` takes a struct with the fields of a vertex, in order. The game's own vertex can have smaller types than the shader's:

| In the shader | In the game |
| --- | --- |
| `float`, `Vector2`, `Vector3`, `Vector4` | The same, or smaller numbers that become 0 to 1 or -1 to 1, such as the bytes of a color |
| `uint`, `int` | The same |
| `UInt2` | 2 `uint`s, `ushort`s or bytes |
| `UInt4` | 4 `uint`s, `ushort`s or bytes, such as the joints that move a vertex |

Whole numbers that go on to `FragmentMain` aren't mixed: all pixels of a triangle get those of one of its corners.

## Only in the fragment stage

- `Discard()` draws nothing for this pixel, such as in the holes of a fence. In a test, it throws a `PixelDiscardedException`.
- `Ddx(value)` and `Ddy(value)` say how much a value changes to the next pixel, to the right and down. GPUs calculate pixels in groups of 4 for this. In a test there's only one, so they throw a `NotSupportedException`: test the functions that don't use them.

### Depth

`FragmentMain` can also return a depth, which the GPU compares and writes instead of the triangle's own. It returns a struct with the color and a `float` that has `[Depth]`, from 0 to 1:

```csharp
public struct Output
{
    public Vector4 Color;
    [Depth] public float Depth;
}
```

- The GPU can't skip hidden pixels early then, so only do this when the depth has to be another one.
- `input.Position.Z` is the triangle's depth, if `Position` is the field with `[Position]`. `X` and `Y` are the pixel's center in pixels, from the top left.
- To only draw depth, such as for shadows, `FragmentMain` can return nothing: `public void FragmentMain() { }`. The pipeline and the render pass have no color then.
- A `Texture2D` or `Texture2DArray` can be a depth texture: the depth is the `X` of what `Sample` returns. Create it with `GpuTextureUsages.DepthStencilRenderTarget | GpuTextureUsages.Sampler`.

## What shaders can use

- **Types:** `float`, `int`, `uint`, `bool`, `Vector2`, `Vector3`, `Vector4`, `Matrix4x4`, `UInt2` and `UInt4` (2 and 4 whole numbers), and structs of them. `Texture2D`, `Texture2DArray`, `TextureCube`, `StorageTexture2D` and `WritableTexture2D` for [textures](#textures), and `StorageBuffer<T>` and `WritableStorageBuffer<T>` for [storage buffers](#storage-buffers).
- **Code:** `if`, loops and math.
- **Methods:** your own, in the shader or as static methods of other classes, also in other files with `#:include`. Methods of the shader can read its uniforms. `ref` and `out` parameters aren't there yet.
- **Methods of structs:** `ray.At(2)`, and properties with code, such as `public float Area => Size.X * Size.Y;`. Also of the uniforms' struct, so the game can use them too. They can't change the struct, but can return a changed copy.
- **Fields:** `const`, and `static readonly` with a value. Structs can have any fields of the types above. A shader has no fields that change: GPUs run it for many pixels at once, so use local variables and parameters.
- **Math:** the functions of `Shader`, which are HLSL's, and the usual ones of `MathF` and the vectors. Use `color.XYZ` for some of a vector's values.
- **Matrices:** the same code gives the same result as in the game, so there's nothing to transpose. `world * view * projection` is in that order, and `Vector4.Transform(position, matrix)` moves a position with it. For a direction, use `Vector3.TransformNormal`. Make matrices in the game, with functions like `Matrix4x4.CreateRotationY`, and give them to the shader as uniforms: these functions and `Matrix4x4.Invert` aren't there in shaders.
- **Stages:** `VertexMain` takes `[VertexId]` or a struct with the fields of a vertex in order, and `[InstanceId]` when the same vertices are drawn several times. `FragmentMain` takes what `VertexMain` returns, and returns the color, the color and a [depth](#depth), or nothing. `ComputeMain` takes `[ThreadId]`, and returns nothing.

Anything else, such as classes, strings and arrays, is an error.

In uniforms, a vector can't go across a multiple of 16 bytes, because GPUs can't read that: put a `float` after each `Vector3`. Matrices start at a multiple of 16 bytes: put them first. Assetyard says so when one does.

## Errors and warnings

The package has analyzers, so your editor shows these while you write. `assetyard cook` and `assetyard watch` print the same ones, with their file and line.

**Errors:** the shader can't be cooked.

| ID | What's wrong | More |
| --- | --- | --- |
| `BLSHADER0001` | The file doesn't have one shader | The file needs one class that inherits from `Shader` |
| `BLSHADER0002` | The shader has no main function | The shader needs a `VertexMain` or a `FragmentMain`, or both, or a `ComputeMain` |
| `BLSHADER0003` | The shader has a main function twice | There are two `VertexMain`, two `FragmentMain` or two `ComputeMain` |
| `BLSHADER0004` | A main function has the wrong parameters | `VertexMain` takes `[VertexId] uint`, `[InstanceId] uint` and one struct with the fields of a vertex, `FragmentMain` what `VertexMain` returns, and `ComputeMain` `[ThreadId] uint`, or `[ThreadId] UInt2` for rows of threads |
| `BLSHADER0005` | A main function returns the wrong type | `VertexMain` returns the `[Position]`, `FragmentMain` a `Vector4`, a struct with a `Vector4` and a `float` that has `[Depth]`, or nothing, and `ComputeMain` nothing |
| `BLSHADER0006` | A field can't go from one stage to the next | `[Position]` is a `Vector4`. Other fields are numbers and vectors. `[Depth]` is only for what `FragmentMain` returns |
| `BLSHADER0007` | A compute shader has other stages | Put `ComputeMain` in a file of its own |
| `BLSHADER0008` | `ComputeMain` doesn't say how many threads are in a group | Write `[ThreadsPerGroup(64)]` before it, or `[ThreadsPerGroup(8, 8)]` for a thread for each pixel. A group has 1 to 1024 threads |
| `BLSHADER0011` | A parameter doesn't say whose uniforms it has | A shader has one constructor, and its parameters have `[VertexUniforms]`, `[FragmentUniforms]` or `[ComputeUniforms]`. Only textures and storage buffers have neither |
| `BLSHADER0012` | A type can't be in uniforms | Use numbers and vectors: a `uint` instead of a `bool`, and no structs in structs yet |
| `BLSHADER0013` | A uniform goes across 16 bytes | GPUs can't read a vector that goes across a multiple of 16 bytes: move it, or put a `float` before it. Matrices start at a multiple of 16 bytes |
| `BLSHADER0014` | A stage uses the uniforms of another one | Give this stage uniforms of its own |
| `BLSHADER0021` | A shader can't use this type | Such as `double`, `string`, arrays and classes |
| `BLSHADER0022` | A shader can't use this C# | GPUs can't run it, or Assetyard can't translate it yet |
| `BLSHADER0023` | A function calls itself | GPUs can't do that: use a loop |
| `BLSHADER0024` | A shader uses a field that can change | Use a local variable, a `const`, or a `static readonly` with its value |
| `BLSHADER0025` | A shader can't use this struct | Structs need fields and no `[StructLayout]`, and only those of a `record struct` are made with a constructor |
| `BLSHADER0026` | A method of a struct changes it | Change a copy and return that: `var moved = this; moved.Position += offset; return moved;` |
| `BLSHADER0027` | A stage uses a function that only the fragment stage has | `Discard`, `Ddx` and `Ddy` are for pixels. Instead of a texture's `Sample`, use `SampleLevel` |
| `BLSHADER0031` | A stage uses a texture or storage buffer that it can't have | The vertex stage can't use textures, and a storage buffer is for the vertex stage or the fragment stage, not both. Only the compute stage can change them |
| `BLSHADER0032` | A texture or storage buffer is used as a value | A shader can only use what's in it, or give it to a function. It can't be in a variable or a struct |
| `BLSHADER0033` | A type can't be in a storage buffer | Use a `uint` instead of a `bool` |

**Warnings:** the shader works, but could be better.

| ID | What it says |
| --- | --- |
| `BLSHADER0101` | A statement does more than 3 calculations. Give the steps names. Operators, calls and `new` with values that aren't constants count; `new Vector2(1, 2)` doesn't |
| `BLSHADER0102` | There's a calculation in a result of `? :`. Use `if`, or give both results names first |
| `BLSHADER0103` | A main function isn't `public`, so a test can't call it |

The package also has the [code style rule](https://github.com/bottlenoselabs/sdk/blob/main/docs/reference.md#parameters-on-their-own-lines) of our SDKs, for shaders and the files they include:

| ID | What it says |
| --- | --- |
| `BLSTYLE0001` | A declaration with 3 or more parameters doesn't have each on its own line |

Projects that use the package to run a shader on the CPU, such as for tests, don't get it.

A shader with warnings is still cooked. Change them in `.editorconfig`, or turn one off for some lines with `#pragma warning disable`. Errors can't be turned off:

```ini
[*.cs]
assetyard_shader_max_calculations = 5
dotnet_diagnostic.BLSHADER0102.severity = none
# The shader isn't cooked then, also in CI
dotnet_diagnostic.BLSHADER0103.severity = error
```

## Names for vectors

A `Vector3` can be many things, and the compiler can't tell them apart. Say in the name which one it is:

| What it is | Names |
| --- | --- |
| A position, from an origin. Say which origin, or put the space in the name | `blobPosition`, `worldPosition` |
| From one point to another | `blobToPixel`, calculated as `pixelPosition - blobPosition` |
| A direction, with length 1 | `lightDirection`, `surfaceNormal` |
| A velocity. Its length is the speed | `velocity`, `angularVelocity` |
| A size | `windowSize` |

Use a vector when `X` and `Y` have the same calculation, instead of two variables.

To see the HLSL that a shader becomes, run `assetyard extract Glow.shader.cs`.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
