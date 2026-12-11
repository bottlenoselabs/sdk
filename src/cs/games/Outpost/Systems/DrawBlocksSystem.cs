// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Outpost;

internal partial struct DrawBlocksSystem : ISystem
{
    public GpuRenderPass RenderPass;
    public Matrix4x4 ViewProjection;

    public void Execute(in WorldTransform3D transform, in Block block)
    {
        var uniforms = new BlockUniforms(transform.Matrix * ViewProjection, transform.Matrix, block.Color);
        RenderPass.CommandBuffer.PushVertexShaderUniformData(uniforms);
        RenderPass.DrawPrimitives(BlockRenderer.VertexCount, 1, 0, 0);
    }
}
