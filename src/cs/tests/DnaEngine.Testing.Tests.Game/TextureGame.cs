// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     Draws Textures.shader.cs.
/// </summary>
internal class TextureGame(string shaderPath) : ShaderGame(shaderPath)
{
    private readonly List<(GpuTexture Texture, GpuSampler Sampler)> _slots = [];
    private readonly List<GpuTexture> _storageTextures = [];
    private readonly List<IDisposable> _resources = [];

    protected override void OnStart()
    {
        base.OnStart();
        AddSlots();

        // Without a sampler. The shader doesn't use the first one
        _storageTextures.Add(CreateTexture(4, GpuTextureUsages.GraphicsStorageRead));
        _storageTextures.Add(CreateTexture(5, GpuTextureUsages.GraphicsStorageRead));
    }

    /// <summary>
    ///     Adds the 4 textures of the shader.
    /// </summary>
    protected virtual void AddSlots()
    {
        AddSlot(CreateTexture(0), CreateSampler(GpuSamplerFilterMode.Nearest, GpuSamplerAddressMode.Repeat));
        // The one that the shader doesn't use
        AddSlot(CreateTexture(1), CreateSampler(GpuSamplerFilterMode.Nearest, GpuSamplerAddressMode.Repeat));
        AddSlot(CreateTexture(2), CreateSampler(GpuSamplerFilterMode.Linear, GpuSamplerAddressMode.Repeat));
        AddSlot(CreateTexture(3), CreateSampler(GpuSamplerFilterMode.Linear, GpuSamplerAddressMode.ClampToEdge));
    }

    protected void AddSlot(GpuTexture texture, GpuSampler sampler)
    {
        _slots.Add((texture, sampler));
    }

    protected override void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass)
    {
        for (var slot = 0; slot < _slots.Count; slot++)
        {
            renderPass.BindFragmentSampler(_slots[slot].Texture, _slots[slot].Sampler, slot);
        }

        for (var slot = 0; slot < _storageTextures.Count; slot++)
        {
            renderPass.BindFragmentStorageTexture(_storageTextures[slot], slot);
        }
    }

    protected override void OnExit()
    {
        foreach (var resource in _resources)
        {
            resource.Dispose();
        }

        base.OnExit();
    }

    protected GpuSampler CreateSampler(GpuSamplerFilterMode filter, GpuSamplerAddressMode address)
    {
        using var options = new GpuSamplerOptions
        {
            MagnificationFilterMode = filter,
            MinificationFilterMode = filter,
            AddressModeU = address,
            AddressModeV = address
        };
        if (!Device.TryCreateSampler(options, out var sampler))
        {
            throw new InvalidOperationException("Creating a sampler failed.");
        }

        _resources.Add(sampler);
        return sampler;
    }

    protected GpuTexture CreateTexture(
        int width,
        int height,
        GpuTextureFormat format,
        GpuTextureUsages usages)
    {
        using var options = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = format,
            Usage = usages,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        if (!Device.TryCreateTexture(options, out var texture))
        {
            throw new InvalidOperationException("Creating a texture failed.");
        }

        _resources.Add(texture);
        return texture;
    }

    /// <summary>
    ///     Creates the texture with the pixels that <see cref="TexturePixels" /> has for a slot.
    /// </summary>
    protected GpuTexture CreateTexture(int slot, GpuTextureUsages usages = GpuTextureUsages.Sampler)
    {
        var texture = CreateTexture(TexturePixels.Width, TexturePixels.Height, GpuTextureFormat.R8G8B8A8_UNORM, usages);
        var pixels = TexturePixels.GetBytes(slot);
        if (!Device.TryCreateUploadTransferBuffer(pixels.Length, out var transferBuffer))
        {
            throw new InvalidOperationException("Creating a transfer buffer failed.");
        }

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

        return texture;
    }
}
