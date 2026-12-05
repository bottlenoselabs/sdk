// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     Draws Fragments.shader.cs: 2 triangles for each of its columns.
/// </summary>
internal sealed class FragmentGame(string shaderPath) : ShaderGame(shaderPath)
{
    private const int ColumnCount = 8;

    private static readonly Vector2[] Corners = [new(0, 0), new(1, 0), new(1, 1), new(0, 0), new(1, 1), new(0, 1)];

    private GpuDataBuffer _vertices = null!;

    protected override int VertexCount => ColumnCount * Corners.Length;

    protected override void OnStart()
    {
        base.OnStart();
        var vertices = new FragmentVertex[VertexCount];
        for (var i = 0; i < vertices.Length; i++)
        {
            var column = i / Corners.Length;
            var corner = Corners[i % Corners.Length] + new Vector2(column, 0);
            var texCoord = corner / new Vector2(ColumnCount, 1);
            vertices[i] = new FragmentVertex(texCoord, new UShort4(100, 60000, 30000, 7), (uint)column);
        }

        _vertices = CreateBuffer(vertices, GpuDataBufferUsages.Vertex);
    }

    protected override void OnCreatePipeline(GpuGraphicsPipelineOptions options)
    {
        options.SetVertexAttributes<FragmentVertex>();
        options.SetVertexBufferDescription<FragmentVertex>();
    }

    protected override void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass)
    {
        renderPass.BindVertexBuffer(_vertices);
    }

    protected override void OnExit()
    {
        _vertices.Dispose();
        base.OnExit();
    }
}
