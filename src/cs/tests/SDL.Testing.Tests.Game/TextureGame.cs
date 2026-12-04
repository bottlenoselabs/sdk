// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Testing.Tests.Game;

/// <summary>
///     Draws Textures.shader.cs.
/// </summary>
internal sealed class TextureGame(string shaderPath) : ShaderGame(shaderPath)
{
    private readonly List<(GpuTexture Texture, GpuSampler Sampler)> _slots = [];

    protected override void OnStart()
    {
        base.OnStart();
        AddSlot(GpuSamplerFilterMode.Nearest, GpuSamplerAddressMode.Repeat);
        // The one that the shader doesn't use
        AddSlot(GpuSamplerFilterMode.Nearest, GpuSamplerAddressMode.Repeat);
        AddSlot(GpuSamplerFilterMode.Linear, GpuSamplerAddressMode.Repeat);
        AddSlot(GpuSamplerFilterMode.Linear, GpuSamplerAddressMode.ClampToEdge);
    }

    protected override void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass)
    {
        for (var slot = 0; slot < _slots.Count; slot++)
        {
            renderPass.BindFragmentSampler(_slots[slot].Texture, _slots[slot].Sampler, slot);
        }
    }

    protected override void OnExit()
    {
        foreach (var (texture, sampler) in _slots)
        {
            texture.Dispose();
            sampler.Dispose();
        }

        base.OnExit();
    }

    private void AddSlot(GpuSamplerFilterMode filter, GpuSamplerAddressMode address)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.Sampler,
            Width = TexturePixels.Width,
            Height = TexturePixels.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        using var samplerOptions = new GpuSamplerOptions
        {
            MagnificationFilterMode = filter,
            MinificationFilterMode = filter,
            AddressModeU = address,
            AddressModeV = address
        };
        var pixels = TexturePixels.GetBytes(_slots.Count);
        if (!Device.TryCreateTexture(textureOptions, out var texture) ||
            !Device.TryCreateSampler(samplerOptions, out var sampler) ||
            !Device.TryCreateUploadTransferBuffer(pixels.Length, out var transferBuffer))
        {
            throw new InvalidOperationException("Creating a texture failed.");
        }

        _slots.Add((texture, sampler));
        using (transferBuffer)
        {
            pixels.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            var commandBuffer = Device.GetCommandBuffer();
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToTexture(transferBuffer, 0, texture, TexturePixels.Width, TexturePixels.Height);
                copyPass.End();
            }

            commandBuffer.Submit();
        }
    }
}
