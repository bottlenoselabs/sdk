// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

namespace bottlenoselabs.SDL.Testing.Tests.Game;

/// <summary>
///     Draws Storage.shader.cs.
/// </summary>
internal sealed class StorageGame(string shaderPath) : ShaderGame(shaderPath)
{
    private readonly List<GpuDataBuffer> _buffers = [];

    // 2 triangles for each of the shader's 28 columns
    protected override int VertexCount => 28 * 6;

    protected override void OnStart()
    {
        base.OnStart();
        AddBuffer(StorageItems.CreateItems());
        // The one that the shader doesn't use
        AddBuffer(StorageItems.CreateItems());
        AddBuffer(StorageItems.CreateColors());
    }

    protected override void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass)
    {
        for (var slot = 0; slot < _buffers.Count; slot++)
        {
            renderPass.BindVertexStorageBuffer(_buffers[slot], slot);
        }
    }

    protected override void OnExit()
    {
        foreach (var buffer in _buffers)
        {
            buffer.Dispose();
        }

        base.OnExit();
    }

    private void AddBuffer<T>(T[] items)
        where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes<T>(items);
        if (!Device.TryCreateDataBuffer<T>(items.Length, out var buffer, usages: GpuDataBufferUsages.GraphicsStorageRead) ||
            !Device.TryCreateUploadTransferBuffer(bytes.Length, out var transferBuffer))
        {
            throw new InvalidOperationException("Creating a buffer failed.");
        }

        _buffers.Add(buffer);
        using (transferBuffer)
        {
            bytes.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            var commandBuffer = Device.GetCommandBuffer();
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToDataBuffer(transferBuffer, 0, buffer, 0, bytes.Length);
                copyPass.End();
            }

            commandBuffer.Submit();
        }
    }
}
