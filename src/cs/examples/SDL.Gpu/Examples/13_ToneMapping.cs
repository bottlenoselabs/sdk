// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class ToneMapping(Game game) : GpuExample(game)
{
    private const int ThreadsPerGroup = 8;

    private static readonly GpuSwapchainComposition[] Compositions =
    [
        GpuSwapchainComposition.SDR,
        GpuSwapchainComposition.SDRLinear,
        GpuSwapchainComposition.HDRExtendedLinear,
        GpuSwapchainComposition.HDR10ST2084
    ];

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
            if (!Device.LoadComputeShader($"Shaders/ToneMap{ToneMapNames[i]}").TryGetValue(out _toneMapShaders[i]))
            {
                return false;
            }
        }

        if (!Device.LoadComputeShader("Shaders/LinearToSRGB").TryGetValue(out _linearToSRGBShader) ||
            !Device.LoadComputeShader("Shaders/LinearToST2084").TryGetValue(out _linearToST2084Shader) ||
            !Game.TryLoadHdrTexture("Images/memorial.hdr", out _photo, GpuTextureUsages.ComputeStorageRead))
        {
            return false;
        }

        _ = Window.SetSize(_photo.Width, _photo.Height);

        return CreateTexture(GpuTextureFormat.R16G16B16A16_FLOAT).TryGetValue(out _toneMapped) &&
               CreateTexture(GpuTextureFormat.R8G8B8A8_UNORM).TryGetValue(out _converted);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key is KeyboardKey.Left or KeyboardKey.Right)
        {
            var step = e.Key == KeyboardKey.Left ? -1 : 1;
            _compositionIndex = (_compositionIndex + step + Compositions.Length) % Compositions.Length;

            var swapchain = Window.Swapchain!;
            var composition = Compositions[_compositionIndex];
            if (swapchain.IsCompositionSupported(composition))
            {
                _ = swapchain.SetParameters(composition, GpuPresentMode.VSync);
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
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            commandBuffer.Submit();
            return;
        }

        RunShader(commandBuffer, _toneMapShaders[_toneMapIndex]!, _photo!, _toneMapped!);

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
        _ = Window.Swapchain!.SetParameters(GpuSwapchainComposition.SDR, GpuPresentMode.VSync);
        _ = Window.SetSize(640, 480);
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

    private Result<GpuTexture> CreateTexture(GpuTextureFormat format)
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
        return Device.CreateTexture(textureOptions);
    }
}
