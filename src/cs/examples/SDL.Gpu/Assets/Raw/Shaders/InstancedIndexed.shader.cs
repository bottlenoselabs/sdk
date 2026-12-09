// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class InstancedIndexedShader : Shader
{
    private const int ColumnCount = 4;
    private const float CellSize = 2f / ColumnCount;

    public Varyings VertexMain(Vertex vertex, [InstanceId] uint instanceId)
    {
        var column = instanceId % ColumnCount;
        var row = instanceId / ColumnCount;

        var bottomLeft = new Vector2(-1, -1);
        var cell = new Vector2(column, row);
        var cellCenter = bottomLeft + ((cell + new Vector2(0.5f)) * CellSize);

        var scale = CellSize / 2;
        var position = cellCenter + (vertex.Position.XY * scale);

        Varyings output;
        output.Color = vertex.Color;
        output.Position = new Vector4(position, vertex.Position.Z, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        return input.Color;
    }

    internal record struct Vertex(Vector3 Position, Vector4 Color);

    internal struct Varyings
    {
        public Vector4 Color;

        [Position]
        public Vector4 Position;
    }
}
