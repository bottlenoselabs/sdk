// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.ImGui;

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

    public static Result<ImGuiRenderer> Create(GpuDevice device, GpuTextureFormat targetFormat)
    {
        var renderer = new ImGuiRenderer(device);
        var result = renderer.CreatePipeline(targetFormat);
        if (!result.IsError)
        {
            result = renderer.CreateSampler();
        }

        if (result.IsError)
        {
            renderer.Dispose();
            return result.Error;
        }

        return renderer;
    }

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

    public void Draw(
        ImDrawData* drawData,
        GpuCommandBuffer commandBuffer,
        GpuTexture target,
        GpuRenderTargetLoadOperation loadOperation)
    {
        if (UpdateTextures(drawData, commandBuffer).IsError ||
            (drawData->TotalVtxCount > 0 && UploadBuffers(drawData, commandBuffer).IsError))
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

    private void DrawLists(
        ImDrawData* drawData,
        GpuCommandBuffer commandBuffer,
        GpuRenderPass renderPass,
        GpuTexture target)
    {
        if (_pipeline == null || _vertexBuffer == null || _indexBuffer == null || _sampler == null)
        {
            return;
        }

        var scale = new Vector2(2) / drawData->DisplaySize;
        commandBuffer.PushVertexShaderUniformData(new ImGuiVertexUniforms(scale, -Vector2.One - (drawData->DisplayPos * scale)));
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
                DrawCommand(&list->CmdBuffer.Data[j], renderPass, _sampler, drawData->DisplayPos, pixelsPerUnit, target, firstVertex, firstIndex);
            }

            firstVertex += list->VtxBuffer.Size;
            firstIndex += list->IdxBuffer.Size;
        }
    }

    private void DrawCommand(
        ImDrawCmd* command,
        GpuRenderPass renderPass,
        GpuSampler sampler,
        Vector2 displayPosition,
        Vector2 pixelsPerUnit,
        GpuTexture target,
        int firstVertex,
        int firstIndex)
    {
        if (command->UserCallback.Pointer != null || !TryGetTexture(ImDrawCmd_GetTexID(command), out var texture))
        {
            return;
        }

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
        renderPass.CommandBuffer.PushFragmentShaderUniformData(new ImGuiFragmentUniforms(IsSrgb(texture.Format) ? 1u : 0u));
        renderPass.BindFragmentSampler(texture, sampler);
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

    private Result UploadBuffers(ImDrawData* drawData, GpuCommandBuffer commandBuffer)
    {
        var growResult = GrowBuffers(drawData->TotalVtxCount, drawData->TotalIdxCount);
        if (growResult.IsError)
        {
            return growResult;
        }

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
        copyPass.UploadToDataBuffer(_transferBuffer, 0, _vertexBuffer!, 0, vertexSize, true);
        copyPass.UploadToDataBuffer(_transferBuffer, vertexSize, _indexBuffer!, 0, indexSize, true);
        copyPass.End();
        return Result.Success;
    }

    private Result GrowBuffers(int vertexCount, int indexCount)
    {
        if (_transferBuffer != null && vertexCount <= _vertexCapacity && indexCount <= _indexCapacity)
        {
            return Result.Success;
        }

        _transferBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        _transferBuffer = null;
        _indexBuffer = null;
        _vertexBuffer = null;

        _vertexCapacity = Math.Max(vertexCount + (vertexCount / 2), 4096);
        _indexCapacity = Math.Max(indexCount + (indexCount / 2), 8192);
        var vertexBufferResult = _device.CreateDataBuffer<ImGuiVertex>(_vertexCapacity, "ImGui vertices");
        if (!vertexBufferResult.TryGetValue(out _vertexBuffer))
        {
            return vertexBufferResult.Error;
        }

        var indexBufferResult = _device.CreateDataBuffer<ushort>(_indexCapacity, "ImGui indices", GpuDataBufferUsages.Index);
        if (!indexBufferResult.TryGetValue(out _indexBuffer))
        {
            return indexBufferResult.Error;
        }

        var transferBufferResult = _device.CreateUploadTransferBuffer((_vertexCapacity * sizeof(ImGuiVertex)) + (_indexCapacity * sizeof(ushort)));
        return transferBufferResult.TryGetValue(out _transferBuffer) ? Result.Success : transferBufferResult.Error;
    }

    private Result UpdateTextures(ImDrawData* drawData, GpuCommandBuffer commandBuffer)
    {
        if (drawData->Textures == null)
        {
            return Result.Success;
        }

        for (var i = 0; i < drawData->Textures->Size; i++)
        {
            var texture = drawData->Textures->Data[i];
            switch (texture->Status)
            {
                case ImTextureStatus.ImTextureStatus_WantCreate:
                case ImTextureStatus.ImTextureStatus_WantUpdates:
                    var uploadResult = UploadTexture(texture, commandBuffer);
                    if (uploadResult.IsError)
                    {
                        return uploadResult;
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

        return Result.Success;
    }

    private Result UploadTexture(ImTextureData* data, GpuCommandBuffer commandBuffer)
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
            var textureResult = _device.CreateTexture(options);
            if (!textureResult.TryGetValue(out texture))
            {
                return textureResult.Error;
            }

            _lastTextureId++;
            _textures[_lastTextureId] = texture;
            ImTextureData_SetTexID(data, _lastTextureId);
        }

        var size = ImTextureData_GetSizeInBytes(data);
        var transferBufferResult = _device.CreateUploadTransferBuffer(size);
        if (!transferBufferResult.TryGetValue(out var transferBuffer))
        {
            return transferBufferResult.Error;
        }

        using (transferBuffer)
        {
            new ReadOnlySpan<byte>(ImTextureData_GetPixels(data), size).CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            using var copyPass = commandBuffer.BeginCopyPass();
            copyPass.UploadToTexture(transferBuffer, 0, texture, data->Width, data->Height, 1, true);
            copyPass.End();
        }

        ImTextureData_SetStatus(data, ImTextureStatus.ImTextureStatus_OK);
        return Result.Success;
    }

    private Result CreatePipeline(GpuTextureFormat targetFormat)
    {
        var vertexShaderResult = LoadShader(GpuGraphicsShaderStage.Vertex);
        if (!vertexShaderResult.TryGetValue(out var vertexShader))
        {
            return vertexShaderResult.Error;
        }

        using (vertexShader)
        {
            var fragmentShaderResult = LoadShader(GpuGraphicsShaderStage.Fragment);
            if (!fragmentShaderResult.TryGetValue(out var fragmentShader))
            {
                return fragmentShaderResult.Error;
            }

            using (fragmentShader)
            {
                return CreatePipeline(vertexShader, fragmentShader, targetFormat);
            }
        }
    }

    private Result CreatePipeline(
        GpuGraphicsShader vertexShader,
        GpuGraphicsShader fragmentShader,
        GpuTextureFormat targetFormat)
    {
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
        var pipelineResult = _device.CreateGraphicsPipeline(options);
        return pipelineResult.TryGetValue(out _pipeline) ? Result.Success : pipelineResult.Error;
    }

    private Result<GpuGraphicsShader> LoadShader(GpuGraphicsShaderStage stage)
    {
        using var stream = typeof(ImGuiRenderer).Assembly.GetManifestResourceStream("ImGui.shader")!;
        var cookedShader = new byte[stream.Length];
        stream.ReadExactly(cookedShader);
        return _device.CreateGraphicsShader("ImGui", cookedShader, stage);
    }

    private Result CreateSampler()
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
        var samplerResult = _device.CreateSampler(options);
        return samplerResult.TryGetValue(out _sampler) ? Result.Success : samplerResult.Error;
    }
}
