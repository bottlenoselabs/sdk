// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/ToneMapping.c of SDL_gpu_examples: see README.md
using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Shows a photo whose colors can be much brighter than white. Tone mapping makes them darker in a way that looks good, and then they're
///     converted to what the window has: the usual 8 bits for each color, or HDR if the screen can show it.
/// </summary>
internal sealed class ToneMapping(Game game) : GpuExample(game)
{
    // Of the shaders, in each direction. The photo's size is a multiple of it, so there's a thread for each pixel
    private const int ThreadsPerGroup = 8;

    private static readonly GpuSwapchainComposition[] Compositions =
    [
        GpuSwapchainComposition.SDR,
        GpuSwapchainComposition.SDRLinear,
        GpuSwapchainComposition.HDRExtendedLinear,
        GpuSwapchainComposition.HDR10ST2084
    ];

    // There's a shader for each. https://64.github.io/tonemapping explains them
    private static readonly string[] ToneMapNames = ["Reinhard", "ExtendedReinhardLuminance", "Hable", "ACES"];

    private readonly GpuComputeShader?[] _toneMapShaders = new GpuComputeShader?[ToneMapNames.Length];
    private GpuComputeShader? _linearToSRGBShader;
    private GpuComputeShader? _linearToST2084Shader;
    private GpuTexture? _photo;
    private GpuTexture? _toneMapped;
    private GpuTexture? _converted;
    private int _compositionIndex;
    private int _toneMapIndex;

    public override string Status
    {
        get
        {
            var composition = Compositions[_compositionIndex];
            var support = Window.Swapchain!.IsCompositionSupported(composition) ? string.Empty : ", which isn't supported";
            return $"{composition}{support} (Left and Right), {ToneMapNames[_toneMapIndex]} (Up and Down)";
        }
    }

    public override bool TryStart()
    {
        for (var i = 0; i < ToneMapNames.Length; i++)
        {
            if (!Device.TryLoadComputeShader($"Shaders/ToneMap{ToneMapNames[i]}", out _toneMapShaders[i]))
            {
                return false;
            }
        }

        if (!Device.TryLoadComputeShader("Shaders/LinearToSRGB", out _linearToSRGBShader) ||
            !Device.TryLoadComputeShader("Shaders/LinearToST2084", out _linearToST2084Shader) ||
            !Game.TryLoadHdrTexture("Images/memorial.hdr", out _photo, GpuTextureUsages.ComputeStorageRead))
        {
            return false;
        }

        _ = Window.TrySetSize(_photo.Width, _photo.Height);

        // The colors are still linear after tone mapping, and 8 bits aren't enough for those
        return TryCreateTexture(GpuTextureFormat.R16G16B16A16_FLOAT, out _toneMapped) &&
               TryCreateTexture(GpuTextureFormat.R8G8B8A8_UNORM, out _converted);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key is KeyboardKey.Left or KeyboardKey.Right)
        {
            var step = e.Key == KeyboardKey.Left ? -1 : 1;
            _compositionIndex = (_compositionIndex + step + Compositions.Length) % Compositions.Length;

            // Without support, the window stays as it was
            var swapchain = Window.Swapchain!;
            var composition = Compositions[_compositionIndex];
            if (swapchain.IsCompositionSupported(composition))
            {
                _ = swapchain.TrySetParameters(composition, GpuPresentMode.VSync);
            }
        }
        else if (e.Key is KeyboardKey.Up or KeyboardKey.Down)
        {
            var step = e.Key == KeyboardKey.Up ? -1 : 1;
            _toneMapIndex = (_toneMapIndex + step + ToneMapNames.Length) % ToneMapNames.Length;
        }
    }

    public override void OnDraw()
    {
        var commandBuffer = Device.GetCommandBuffer();
        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            // The window is minimized, for example: nothing to draw into this frame
            commandBuffer.Submit();
            return;
        }

        RunShader(commandBuffer, _toneMapShaders[_toneMapIndex]!, _photo!, _toneMapped!);

        // The other two take linear colors, so there's nothing to convert
        var result = _toneMapped!;
        var composition = Window.Swapchain!.Composition;
        if (composition == GpuSwapchainComposition.SDR)
        {
            RunShader(commandBuffer, _linearToSRGBShader!, _toneMapped!, _converted!);
            result = _converted!;
        }
        else if (composition == GpuSwapchainComposition.HDR10ST2084)
        {
            RunShader(commandBuffer, _linearToST2084Shader!, _toneMapped!, _converted!);
            result = _converted!;
        }

        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = result,
                Bounds = new Rectangle { Width = result.Width, Height = result.Height }
            },
            Destination = new GpuBlitInfoTextureRegion
            {
                Texture = swapchainTexture,
                Bounds = new Rectangle { Width = swapchainTexture.Width, Height = swapchainTexture.Height }
            },
            LoadOperation = GpuRenderTargetLoadOperation.DontCare,
            FilterMode = GpuSamplerFilterMode.Nearest
        });
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        // For the other examples
        _ = Window.Swapchain!.TrySetParameters(GpuSwapchainComposition.SDR, GpuPresentMode.VSync);
        _ = Window.TrySetSize(640, 480);
        foreach (var shader in _toneMapShaders)
        {
            shader?.Dispose();
        }

        _linearToSRGBShader?.Dispose();
        _linearToST2084Shader?.Dispose();
        _photo?.Dispose();
        _toneMapped?.Dispose();
        _converted?.Dispose();
    }

    // Each shader reads one texture, and writes another one of the same size
    private static void RunShader(
        GpuCommandBuffer commandBuffer,
        GpuComputeShader shader,
        GpuTexture source,
        GpuTexture destination)
    {
        var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
        {
            TextureWriteBindings = [new() { Texture = destination, IsCycled = true }]
        });
        computePass.BindShader(shader);
        computePass.BindStorageTexture(source);
        computePass.Dispatch(destination.Width / ThreadsPerGroup, destination.Height / ThreadsPerGroup, 1);
        computePass.End();
    }

    private bool TryCreateTexture(GpuTextureFormat format, [NotNullWhen(true)] out GpuTexture? texture)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = format,
            Usage = GpuTextureUsages.ComputeStorageWrite | GpuTextureUsages.ComputeStorageRead | GpuTextureUsages.Sampler,
            Width = _photo!.Width,
            Height = _photo.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return Device.TryCreateTexture(textureOptions, out texture);
    }
}
