// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     Draws Matrices.shader.cs.
/// </summary>
internal sealed class MatrixGame(string shaderPath) : ShaderGame(shaderPath)
{
    protected override void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass)
    {
        commandBuffer.PushVertexShaderUniformData(MatrixUniforms.Create());
        commandBuffer.PushFragmentShaderUniformData(MatrixUniforms.Create());
    }
}
