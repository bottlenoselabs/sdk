// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed class FragmentStorageGame(string shaderPath) : ShaderGame(shaderPath)
{
    private GpuDataBuffer _tints = null!;
    private GpuDataBuffer _items = null!;
    private GpuDataBuffer _colors = null!;

    protected override int VertexCount => 16 * 6;

    protected override void OnStart()
    {
        base.OnStart();
        _tints = CreateBuffer(StorageItems.CreateTints(), GpuDataBufferUsages.GraphicsStorageRead);
        _items = CreateBuffer(StorageItems.CreateItems(), GpuDataBufferUsages.GraphicsStorageRead);
        _colors = CreateBuffer(StorageItems.CreateColors(), GpuDataBufferUsages.GraphicsStorageRead);
    }

    protected override void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass)
    {
        renderPass.BindVertexStorageBuffer(_tints);
        renderPass.BindFragmentStorageBuffer(_items);
        renderPass.BindFragmentStorageBuffer(_colors, 1);
    }

    protected override void OnExit()
    {
        _tints.Dispose();
        _items.Dispose();
        _colors.Dispose();
        base.OnExit();
    }
}
