// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine;
using Examples.SDL.Gpu.Examples;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu;

internal sealed class Game(
    ApplicationOptions options,
    int firstExample,
    ImmutableArray<string> arguments) : ExampleGame<Game>(options, AllExamples, firstExample, arguments)
{
    public static readonly ImmutableArray<ExampleInfo<Game>> AllExamples =
    [
        new(string.Empty, 1, nameof(ClearScreen), game => new ClearScreen(game)),
        new(string.Empty, 2, nameof(ClearScreenMultiWindow), game => new ClearScreenMultiWindow(game)),
        new(string.Empty, 3, nameof(BasicTriangle), game => new BasicTriangle(game)),
        new(string.Empty, 4, nameof(BasicVertexBuffer), game => new BasicVertexBuffer(game)),
        new(string.Empty, 5, nameof(CullMode), game => new CullMode(game)),
        new(string.Empty, 6, nameof(BasicStencil), game => new BasicStencil(game)),
        new(string.Empty, 7, nameof(InstancedIndexed), game => new InstancedIndexed(game)),
        new(string.Empty, 8, nameof(TexturedQuad), game => new TexturedQuad(game)),
        new(string.Empty, 9, nameof(TexturedAnimatedQuad), game => new TexturedAnimatedQuad(game)),
        new(string.Empty, 10, nameof(Clear3DSlice), game => new Clear3DSlice(game)),
        new(string.Empty, 11, nameof(BasicCompute), game => new BasicCompute(game)),
        new(string.Empty, 12, nameof(ComputeUniforms), game => new ComputeUniforms(game)),
        new(string.Empty, 13, nameof(ToneMapping), game => new ToneMapping(game)),
        new(string.Empty, 14, nameof(CustomSampling), game => new CustomSampling(game)),
        new(string.Empty, 15, nameof(DrawIndirect), game => new DrawIndirect(game)),
        new(string.Empty, 16, nameof(ComputeSampler), game => new ComputeSampler(game)),
        new(string.Empty, 17, nameof(CopyAndReadback), game => new CopyAndReadback(game)),
        new(string.Empty, 18, nameof(CopyConsistency), game => new CopyConsistency(game)),
        new(string.Empty, 19, nameof(Texture2DArray), game => new Texture2DArray(game)),
        new(string.Empty, 20, nameof(TriangleMSAA), game => new TriangleMSAA(game)),
        new(string.Empty, 21, nameof(Cubemap), game => new Cubemap(game)),
        new(string.Empty, 22, nameof(WindowResize), game => new WindowResize(game)),
        new(string.Empty, 23, nameof(Blit2DArray), game => new Blit2DArray(game)),
        new(string.Empty, 24, nameof(BlitCube), game => new BlitCube(game)),
        new(string.Empty, 25, nameof(BlitMirror), game => new BlitMirror(game)),
        new(string.Empty, 26, nameof(GenerateMipmaps), game => new GenerateMipmaps(game)),
        new(string.Empty, 27, nameof(Latency), game => new Latency(game)),
        new(string.Empty, 28, nameof(DepthSampler), game => new DepthSampler(game)),
        new(string.Empty, 29, nameof(DepthArray), game => new DepthArray(game)),
        new(string.Empty, 30, nameof(ComputeSpriteBatch), game => new ComputeSpriteBatch(game)),
        new(string.Empty, 31, nameof(PullSpriteBatch), game => new PullSpriteBatch(game)),
        new(string.Empty, 32, nameof(TextureTypeTest), game => new TextureTypeTest(game)),
        new(string.Empty, 33, nameof(CompressedTextures), game => new CompressedTextures(game)),
        new(string.Empty, 34, nameof(Bloom), game => new Bloom(game)),
        new(string.Empty, 35, nameof(UploadStride), game => new UploadStride(game))
    ];

    public GpuDevice Device { get; private set; } = null!;

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions
        {
            Title = "SDL GPU Examples",
            Width = Example.Width,
            Height = Example.Height,
            IsResizable = false
        };
        var windowResult = CreateWindow(windowOptions);
        if (!windowResult.TryGetValue(out var window))
        {
            ExitWithError(windowResult.Error.Message);
            return;
        }

        Window = window;
        var deviceResult = CreateGpuDevice();
        if (!deviceResult.TryGetValue(out var device))
        {
            ExitWithError(deviceResult.Error.Message);
            return;
        }

        Device = device;
        if (Device.ClaimWindow(Window).IsError)
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        StartExample();
    }

    protected override void OnEvent(in SDL_Event e)
    {
        if (e.type == (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED)
        {
            Exit();
        }
    }

    protected override void OnExit()
    {
        StopExample();
        if (Device != null)
        {
            Device.ReleaseWindow(Window);
            Device.Dispose();
        }

        base.OnExit();
    }

    protected override string GetFailedMessage(string title)
    {
        return $"{title} couldn't start. If its shaders aren't cooked, cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/examples/SDL.Gpu";
    }
}
