# GPU examples

Small examples of SDL's GPU API in C#. Each is in one file in [Examples](Examples), with its shaders in [Assets/Raw/Shaders](Assets/Raw/Shaders), which are in C# too. They need a GPU: Metal on macOS, Direct3D 12 or Vulkan on Windows, and Vulkan on Linux.

Run these in the repository's root folder:

```bash
ext/build-sdl.sh                                                        # Once: the native SDL library, in lib/
ext/build-shadercross.sh                                                # Once: SDL_shadercross, in lib/shadercross/
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/examples/Gpu
dotnet run --project src/cs/examples/Gpu
```

Keys 1 and 2 go to the previous and the next example, and Escape quits. To start with one, add its name: `dotnet run --project src/cs/examples/Gpu -- BasicTriangle`. To change shaders while it runs, use `watch` instead of `cook`, in another terminal.

| Example | What it shows | Keys |
| --- | --- | --- |
| `ClearScreen` | A render pass that fills the window with a color |  |
| `ClearScreenMultiWindow` | Two windows with one GPU device |  |
| `BasicTriangle` | A triangle that the shader makes, a viewport and a scissor rectangle | Left, Down, Right |
| `BasicVertexBuffer` | Vertices in a buffer |  |
| `CullMode` | Front and back faces | Left, Right |
| `BasicStencil` | A triangle with a hole, where another one was drawn |  |
| `InstancedIndexed` | Indices, and many instances with one draw call | Left, Right, Up |
| `TexturedQuad` | A texture, with each kind of sampler | Left, Right |
| `TexturedAnimatedQuad` | Matrices and colors as uniforms, and see-through pixels |  |
| `Clear3DSlice` | The slices of a 3D texture |  |
| `BasicCompute` | A compute shader that fills a texture |  |
| `ComputeUniforms` | A compute shader with uniforms, in each frame |  |
| `ComputeSampler` | A compute shader that reads a texture | Left, Right |

`Game.cs` has the window and the list of examples. `Uploads.cs`, `Samplers.cs` and the vertices are for more than one example.

## Where they're from

These are changed versions of the [SDL_gpu_examples](https://github.com/TheSpydog/SDL_gpu_examples) by Caleb Cornett, which are in C and HLSL. They were rewritten in C# for this repository's engine, and aren't the original software. `ravioli.bmp` is theirs, unchanged. This is their license:

```text
Copyright (C) 2024 Caleb Cornett <caleb.cornett@outlook.com>

This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:

1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
```
