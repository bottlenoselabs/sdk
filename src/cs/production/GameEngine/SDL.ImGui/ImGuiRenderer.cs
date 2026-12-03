// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.ImGui;

// Draws what ImGui made of a frame, with the GPU API
internal sealed unsafe class ImGuiRenderer : IDisposable
{
    private readonly GpuDevice _device;
    private readonly Dictionary<ulong, GpuTexture> _textures = [];
    private readonly Dictionary<ulong, GpuTexture> _gameTextures = [];
    private GpuGraphicsPipeline? _pipeline;
    private GpuSampler? _sampler;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private GpuTransferBuffer? _transferBuffer;
    private int _vertexCapacity;
    private int _indexCapacity;
    private ulong _lastTextureId;

    private ImGuiRenderer(GpuDevice device)
    {
        _device = device;
    }

    public static bool TryCreate(GpuDevice device, GpuTextureFormat targetFormat, [NotNullWhen(true)] out ImGuiRenderer? renderer)
    {
        renderer = new ImGuiRenderer(device);
        if (renderer.TryCreatePipeline(targetFormat) && renderer.TryCreateSampler())
        {
            return true;
        }

        renderer.Dispose();
        renderer = null;
        return false;
    }

    // For this frame only, so nothing is kept of a texture that the game replaces or disposes
    public ulong AddGameTexture(GpuTexture texture)
    {
        foreach (var (id, gameTexture) in _gameTextures)
        {
            if (gameTexture == texture)
            {
                return id;
            }
        }

        _lastTextureId++;
        _gameTextures.Add(_lastTextureId, texture);
        return _lastTextureId;
    }

    public void ClearGameTextures()
    {
        _gameTextures.Clear();
    }

    public void Draw(ImDrawData* drawData, GpuCommandBuffer commandBuffer, GpuTexture target, GpuRenderTargetLoadOperation loadOperation)
    {
        // The textures even when there's nothing to draw: ImGui waits for them
        if (!TryUpdateTextures(drawData, commandBuffer) ||
            (drawData->TotalVtxCount > 0 && !TryUploadBuffers(drawData, commandBuffer)))
        {
            return;
        }

        if (drawData->TotalVtxCount == 0 && loadOperation == GpuRenderTargetLoadOperation.Load)
        {
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(
            null,
            new GpuRenderTargetInfoColor
            {
                Texture = target,
                LoadOperation = loadOperation,
                StoreOp = GpuRenderTargetStoreOp.Store
            });

        if (drawData->TotalVtxCount > 0)
        {
            DrawLists(drawData, commandBuffer, renderPass, target);
        }

        renderPass.End();
    }

    public void Dispose()
    {
        foreach (var texture in _textures.Values)
        {
            texture.Dispose();
        }

        _textures.Clear();
        _gameTextures.Clear();
        _transferBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        _sampler?.Dispose();
        _pipeline?.Dispose();
    }

    private void DrawLists(ImDrawData* drawData, GpuCommandBuffer commandBuffer, GpuRenderPass renderPass, GpuTexture target)
    {
        var scale = new Vector2(2) / drawData->DisplaySize;
        commandBuffer.PushVertexShaderUniformData(new Uniforms(scale, -Vector2.One - (drawData->DisplayPos * scale)));
        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);
        renderPass.BindIndexBuffer(_indexBuffer);

        var firstVertex = 0;
        var firstIndex = 0;
        var pixelsPerUnit = new Vector2(target.Width, target.Height) / drawData->DisplaySize;
        for (var i = 0; i < drawData->CmdLists.Size; i++)
        {
            var list = drawData->CmdLists.Data[i];
            for (var j = 0; j < list->CmdBuffer.Size; j++)
            {
                DrawCommand(&list->CmdBuffer.Data[j], renderPass, drawData->DisplayPos, pixelsPerUnit, target, firstVertex, firstIndex);
            }

            firstVertex += list->VtxBuffer.Size;
            firstIndex += list->IdxBuffer.Size;
        }
    }

    private void DrawCommand(
        ImDrawCmd* command,
        GpuRenderPass renderPass,
        Vector2 displayPosition,
        Vector2 pixelsPerUnit,
        GpuTexture target,
        int firstVertex,
        int firstIndex)
    {
        // Callbacks draw something of their own with the native API, which this can't offer them
        if (command->UserCallback.Pointer != null || !TryGetTexture(ImDrawCmd_GetTexID(command), out var texture))
        {
            return;
        }

        // The part of the target to draw in. SDL doesn't accept one that's partly outside
        var clip = command->ClipRect;
        var size = new Vector2(target.Width, target.Height);
        var minimum = Vector2.Clamp((new Vector2(clip.X, clip.Y) - displayPosition) * pixelsPerUnit, Vector2.Zero, size);
        var maximum = Vector2.Clamp((new Vector2(clip.Z, clip.W) - displayPosition) * pixelsPerUnit, Vector2.Zero, size);
        var width = (int)maximum.X - (int)minimum.X;
        var height = (int)maximum.Y - (int)minimum.Y;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        renderPass.SetScissorRectangle(new Rectangle { X = (int)minimum.X, Y = (int)minimum.Y, Width = width, Height = height });
        renderPass.CommandBuffer.PushFragmentShaderUniformData(IsSrgb(texture.Format) ? 1u : 0u);
        renderPass.BindFragmentSampler(texture, _sampler);
        renderPass.DrawPrimitivesIndexed(
            (int)command->ElemCount, 1, firstIndex + (int)command->IdxOffset, firstVertex + (int)command->VtxOffset, 0);
    }

    private bool TryGetTexture(ulong id, [NotNullWhen(true)] out GpuTexture? texture)
    {
        return _textures.TryGetValue(id, out texture) || (_gameTextures.TryGetValue(id, out texture) && !texture.IsDisposed);
    }

    private static bool IsSrgb(GpuTextureFormat format)
    {
        return format is
            (>= GpuTextureFormat.R8G8B8A8_UNORM_SRGB and <= GpuTextureFormat.BC7_RGBA_UNORM_SRGB) or
            (>= GpuTextureFormat.ASTC_4x4_UNORM_SRGB and <= GpuTextureFormat.ASTC_12x12_UNORM_SRGB);
    }

    private bool TryUploadBuffers(ImDrawData* drawData, GpuCommandBuffer commandBuffer)
    {
        if (!TryGrowBuffers(drawData->TotalVtxCount, drawData->TotalIdxCount))
        {
            return false;
        }

        // Cycled: the GPU can still be drawing the previous frame with what the buffers had
        var vertexSize = drawData->TotalVtxCount * sizeof(ImGuiVertex);
        var indexSize = drawData->TotalIdxCount * sizeof(ushort);
        var data = _transferBuffer!.MapAsSpan(true);
        var vertices = MemoryMarshal.Cast<byte, ImDrawVert>(data[..vertexSize]);
        var indices = MemoryMarshal.Cast<byte, ushort>(data.Slice(vertexSize, indexSize));
        for (var i = 0; i < drawData->CmdLists.Size; i++)
        {
            var list = drawData->CmdLists.Data[i];
            new ReadOnlySpan<ImDrawVert>(list->VtxBuffer.Data, list->VtxBuffer.Size).CopyTo(vertices);
            new ReadOnlySpan<ushort>(list->IdxBuffer.Data, list->IdxBuffer.Size).CopyTo(indices);
            vertices = vertices[list->VtxBuffer.Size..];
            indices = indices[list->IdxBuffer.Size..];
        }

        _transferBuffer.Unmap();

        using var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToDataBuffer(_transferBuffer, 0, _vertexBuffer, 0, vertexSize, true);
        copyPass.UploadToDataBuffer(_transferBuffer, vertexSize, _indexBuffer, 0, indexSize, true);
        copyPass.End();
        return true;
    }

    private bool TryGrowBuffers(int vertexCount, int indexCount)
    {
        if (_transferBuffer != null && vertexCount <= _vertexCapacity && indexCount <= _indexCapacity)
        {
            return true;
        }

        _transferBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        _transferBuffer = null;
        _indexBuffer = null;
        _vertexBuffer = null;

        // More than needed now, so that opening one more window doesn't make new buffers every time
        _vertexCapacity = Math.Max(vertexCount + (vertexCount / 2), 4096);
        _indexCapacity = Math.Max(indexCount + (indexCount / 2), 8192);
        return _device.TryCreateDataBuffer<ImGuiVertex>(_vertexCapacity, out _vertexBuffer, "ImGui vertices") &&
               _device.TryCreateDataBuffer<ushort>(_indexCapacity, out _indexBuffer, "ImGui indices", GpuDataBufferUsages.Index) &&
               _device.TryCreateUploadTransferBuffer(
                   (_vertexCapacity * sizeof(ImGuiVertex)) + (_indexCapacity * sizeof(ushort)), out _transferBuffer);
    }

    // ImGui's fonts: it adds letters as they're first shown, and makes a bigger texture when they no longer fit
    private bool TryUpdateTextures(ImDrawData* drawData, GpuCommandBuffer commandBuffer)
    {
        if (drawData->Textures == null)
        {
            return true;
        }

        for (var i = 0; i < drawData->Textures->Size; i++)
        {
            var texture = drawData->Textures->Data[i];
            switch (texture->Status)
            {
                case ImTextureStatus.ImTextureStatus_WantCreate:
                case ImTextureStatus.ImTextureStatus_WantUpdates:
                    if (!TryUploadTexture(texture, commandBuffer))
                    {
                        return false;
                    }

                    break;

                case ImTextureStatus.ImTextureStatus_WantDestroy when texture->UnusedFrames > 0:
                    _textures[texture->TexID].Dispose();
                    _textures.Remove(texture->TexID);
                    ImTextureData_SetTexID(texture, 0);
                    ImTextureData_SetStatus(texture, ImTextureStatus.ImTextureStatus_Destroyed);
                    break;
            }
        }

        return true;
    }

    private bool TryUploadTexture(ImTextureData* data, GpuCommandBuffer commandBuffer)
    {
        if (!_textures.TryGetValue(data->TexID, out var texture))
        {
            using var options = new GpuTextureOptions
            {
                Name = "ImGui",
                Type = GpuTextureType.TwoDimensional,
                Format = GpuTextureFormat.R8G8B8A8_UNORM,
                Usage = GpuTextureUsages.Sampler,
                Width = data->Width,
                Height = data->Height,
                LayersCountOrDepth = 1,
                MipmapLevelsCount = 1
            };
            if (!_device.TryCreateTexture(options, out texture))
            {
                return false;
            }

            _lastTextureId++;
            _textures[_lastTextureId] = texture;
            ImTextureData_SetTexID(data, _lastTextureId);
        }

        // All of it, not only what changed: that's rare, and happens when text is shown for the first time
        var size = ImTextureData_GetSizeInBytes(data);
        if (!_device.TryCreateUploadTransferBuffer(size, out var transferBuffer))
        {
            return false;
        }

        // SDL keeps the buffer until the GPU has copied it
        using (transferBuffer)
        {
            new ReadOnlySpan<byte>(ImTextureData_GetPixels(data), size).CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            using var copyPass = commandBuffer.BeginCopyPass();
            copyPass.UploadToTexture(transferBuffer, 0, texture, data->Width, data->Height, 1, true);
            copyPass.End();
        }

        ImTextureData_SetStatus(data, ImTextureStatus.ImTextureStatus_OK);
        return true;
    }

    private bool TryCreatePipeline(GpuTextureFormat targetFormat)
    {
        using var vertexShader = LoadShader("ImGui.vert", GpuGraphicsShaderStage.Vertex);
        using var fragmentShader = LoadShader("ImGui.frag", GpuGraphicsShaderStage.Fragment);
        if (vertexShader == null || fragmentShader == null)
        {
            return false;
        }

        using var options = new GpuGraphicsPipelineOptions
        {
            VertexShader = vertexShader,
            FragmentShader = fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        options.SetRenderTargetColor(targetFormat);
        options.SetVertexAttributes<ImGuiVertex>();
        options.SetVertexBufferDescription<ImGuiVertex>();
        options.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.None;
        var blendState = options.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.SourceAlpha;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        return _device.TryCreateGraphicsPipeline(options, out _pipeline);
    }

    private GpuGraphicsShader? LoadShader(string name, GpuGraphicsShaderStage stage)
    {
        var (format, extension, entryPoint) = _device.SupportedShaderFormats switch
        {
            var formats when (formats & GpuShaderFormats.SPIRV) != 0 => (GpuShaderFormats.SPIRV, ".spv", "main"),
            var formats when (formats & GpuShaderFormats.MSL) != 0 => (GpuShaderFormats.MSL, ".msl", "main0"),
            _ => (GpuShaderFormats.DXIL, ".dxil", "main")
        };

        using var stream = typeof(ImGuiRenderer).Assembly.GetManifestResourceStream(name + extension)!;
        var code = new byte[stream.Length];
        stream.ReadExactly(code);
        fixed (byte* codePointer = code)
        {
            using var options = new GpuGraphicsShaderOptions
            {
                DataPointer = (IntPtr)codePointer,
                DataSize = code.Length,
                Format = format,
                EntryPoint = entryPoint,
                Stage = stage,
                SamplerCount = stage == GpuGraphicsShaderStage.Fragment ? 1 : 0,
                UniformBufferCount = 1
            };
            return _device.TryCreateGraphicsShader(options, out var shader) ? shader : null;
        }
    }

    private bool TryCreateSampler()
    {
        using var options = new GpuSamplerOptions
        {
            MagnificationFilterMode = GpuSamplerFilterMode.Linear,
            MinificationFilterMode = GpuSamplerFilterMode.Linear,
            MipMapMode = GpuSamplerMipmapMode.Linear,
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge,
            AddressModeW = GpuSamplerAddressMode.ClampToEdge
        };
        return _device.TryCreateSampler(options, out _sampler);
    }

    // The same as in ImGui.vert.hlsl
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Uniforms(Vector2 Scale, Vector2 Translation);
}
