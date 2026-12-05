# SDL GPU examples

Small examples of SDL's GPU API in C#. Each is in one file in [Examples](Examples), with its shaders in [Assets/Raw/Shaders](Assets/Raw/Shaders), which are in C# too. They need a GPU: Metal on macOS, Direct3D 12 or Vulkan on Windows, and Vulkan on Linux.

Run these in the repository's root folder:

```bash
ext/build-sdl.sh                                                        # Once: the native SDL library, in lib/
ext/build-shadercross.sh                                                # Once: SDL_shadercross, in lib/shadercross/
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/examples/SDL.Gpu
dotnet run --project src/cs/examples/SDL.Gpu
```

Keys 1 and 2, or page up and page down, go to the previous and the next example, and Escape quits. To start with one, add its name or number: `dotnet run --project src/cs/examples/SDL.Gpu -- BasicTriangle`. To change shaders while it runs, use `watch` instead of `cook`, in another terminal.

| Number | Example | What it shows | Keys |
| --- | --- | --- | --- |
| 1 | [`ClearScreen`](Examples/01_ClearScreen.cs) | A render pass that fills the window with a color |  |
| 2 | [`ClearScreenMultiWindow`](Examples/02_ClearScreenMultiWindow.cs) | Two windows with one GPU device |  |
| 3 | [`BasicTriangle`](Examples/03_BasicTriangle.cs) | A triangle that the shader makes, a viewport and a scissor rectangle | Left, Down, Right |
| 4 | [`BasicVertexBuffer`](Examples/04_BasicVertexBuffer.cs) | Vertices in a buffer |  |
| 5 | [`CullMode`](Examples/05_CullMode.cs) | Front and back faces | Left, Right |
| 6 | [`BasicStencil`](Examples/06_BasicStencil.cs) | A triangle with a hole, where another one was drawn |  |
| 7 | [`InstancedIndexed`](Examples/07_InstancedIndexed.cs) | Indices, and many instances with one draw call | Left, Right, Up |
| 8 | [`TexturedQuad`](Examples/08_TexturedQuad.cs) | A texture, with each kind of sampler | Left, Right |
| 9 | [`TexturedAnimatedQuad`](Examples/09_TexturedAnimatedQuad.cs) | Matrices and colors as uniforms, and see-through pixels |  |
| 10 | [`Clear3DSlice`](Examples/10_Clear3DSlice.cs) | The slices of a 3D texture |  |
| 11 | [`BasicCompute`](Examples/11_BasicCompute.cs) | A compute shader that fills a texture |  |
| 12 | [`ComputeUniforms`](Examples/12_ComputeUniforms.cs) | A compute shader with uniforms, in each frame |  |
| 13 | [`ToneMapping`](Examples/13_ToneMapping.cs) | Making bright colors fit the screen, and windows with HDR | Left, Right, Up, Down |
| 14 | [`CustomSampling`](Examples/14_CustomSampling.cs) | A shader that reads pixels without a sampler | Left, Right |
| 15 | [`DrawIndirect`](Examples/15_DrawIndirect.cs) | Draw calls that are in a buffer on the GPU |  |
| 16 | [`ComputeSampler`](Examples/16_ComputeSampler.cs) | A compute shader that reads a texture | Left, Right |
| 17 | [`CopyAndReadback`](Examples/17_CopyAndReadback.cs) | Copying a texture and a buffer, and getting them back from the GPU |  |
| 18 | [`CopyConsistency`](Examples/18_CopyConsistency.cs) | Changing a buffer and a texture between two draw calls |  |
| 19 | [`Texture2DArray`](Examples/19_Texture2DArray.cs) | Two images in one texture: the shader chooses which one it reads |  |
| 20 | [`TriangleMSAA`](Examples/20_TriangleMSAA.cs) | Smooth edges, with several samples per pixel | Left, Right |
| 21 | [`Cubemap`](Examples/21_Cubemap.cs) | A texture with the six sides of a cube, such as for the sky, from its center | Left, Right |
| 22 | [`WindowResize`](Examples/22_WindowResize.cs) | Changing the size of the window | Left, Right |
| 23 | [`Blit2DArray`](Examples/23_Blit2DArray.cs) | Copying the images of a texture array, to half their size |  |
| 24 | [`BlitCube`](Examples/24_BlitCube.cs) | Copying the sides of a cube | Left, Right |
| 25 | [`BlitMirror`](Examples/25_BlitMirror.cs) | Copying a texture to the window, also mirrored |  |
| 26 | [`GenerateMipmaps`](Examples/26_GenerateMipmaps.cs) | Smaller versions of a texture, made by the GPU |  |
| 27 | [`Latency`](Examples/27_Latency.cs) | How many frames it takes until the screen shows what's drawn | Left, Right, Up, Down |
| 28 | [`DepthSampler`](Examples/28_DepthSampler.cs) | A shader that reads how far away everything is, to draw outlines |  |
| 29 | [`DepthArray`](Examples/29_DepthArray.cs) | Drawing only depth, into the two layers of a texture |  |
| 30 | [`ComputeSpriteBatch`](Examples/30_ComputeSpriteBatch.cs) | 8192 sprites, whose vertices a compute shader makes |  |
| 31 | [`PullSpriteBatch`](Examples/31_PullSpriteBatch.cs) | 8192 sprites, whose vertices the vertex shader makes. It's faster |  |
| 32 | [`TextureTypeTest`](Examples/32_TextureTypeTest.cs) | Copying between all types of textures. It's a test of SDL | Left, Right |
| 33 | [`CompressedTextures`](Examples/33_CompressedTextures.cs) | Images in the compressed formats of GPUs | Left, Right |
| 34 | [`Bloom`](Examples/34_Bloom.cs) | A glow around what's brighter than white, in several render passes | Left, Right, Up, Down |
| 35 | [`UploadStride`](Examples/35_UploadStride.cs) | Uploading an image that has unused bytes between its rows |  |

The numbers are the places in SDL_gpu_examples.

The two sprite examples draw as many frames as they can, and the others wait for the screen. Latency moves your mouse after you press Left or Right, until you press one of them again.

`Game.cs` has the window and the list of examples. `Uploads.cs`, `Samplers.cs`, `Sprite.cs`, `Sprites.cs`, `Cube.cs` and the vertices are for more than one example. `HdrImage.cs` reads the photo for Bloom and ToneMapping, and `CompressedImage.cs` the images for CompressedTextures.

## Where they're from

These are changed versions of the [SDL_gpu_examples](https://github.com/TheSpydog/SDL_gpu_examples) by Caleb Cornett, which are in C and HLSL. They were rewritten in C# for this repository's engine, and aren't the original software. The images are theirs, unchanged. This is their license:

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
