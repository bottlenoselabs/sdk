# bottlenoselabs.Assetyard.Shaders

Write shaders for [SDL](https://github.com/libsdl-org/SDL)'s GPU API in C#. [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) translates them to HLSL, and cooks them for Vulkan, Metal and Direct3D 12.

**This is an experiment.** It has what simple shaders need, and textures, matrices, storage buffers and compute shaders aren't there yet. Write those in [HLSL](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/Assetyard/Assetyard.Tool/README.md#shaders), which is cooked to the same `.shader` files.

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

public record struct GlowUniforms(Vector3 Color, float Time, Vector2 Center);
```

```csharp
commandBuffer.PushFragmentShaderUniformData(new GlowUniforms(color, time, center));
```

## What shaders can use

- **Types:** `float`, `int`, `uint`, `bool`, `Vector2`, `Vector3`, `Vector4`, and structs of them.
- **Code:** `if`, loops and math.
- **Methods:** your own, in the shader or as static methods of other classes, also in other files with `#:include`. Methods of the shader can read its uniforms. `ref` and `out` parameters, and methods of structs, aren't there yet.
- **Fields:** `const`, and `static readonly` with a value. Structs can have any fields of the types above. A shader has no fields that change: GPUs run it for many pixels at once, so use local variables and parameters.
- **Math:** the functions of `Shader`, which are HLSL's, and the usual ones of `MathF` and the vectors. Use `color.XYZ` for some of a vector's values.
- **Stages:** `VertexMain` takes `[VertexId]`, or a struct with the fields of a vertex in order. `FragmentMain` takes what `VertexMain` returns, and returns the color.

Anything else, such as classes, strings and arrays, is an error with its file and line.

In uniforms, a vector can't go across a multiple of 16 bytes, because GPUs can't read that: put a `float` after each `Vector3`. Assetyard says so when one does.

To see the HLSL that a shader becomes, run `assetyard extract Glow.shader.cs`.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
