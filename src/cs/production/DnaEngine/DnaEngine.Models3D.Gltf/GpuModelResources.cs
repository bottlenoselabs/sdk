// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class GpuModelResources(GltfModel source) : IDisposable
{
    private readonly List<IDisposable> _items = [];

    public GltfModel Source { get; } = source with { VertexArrays = [], IndexArrays = [], Images = [] };

    public ImmutableArray<string> MorphTargets { get; } = [.. source.Nodes.SelectMany(node => node.MorphNames).Distinct()];

    public int VertexCount { get; } = source.VertexArrays.Sum(vertices => vertices.Length);

    public int IndexCount { get; } = source.IndexArrays.Sum(indices => indices.Length);

    public GpuDataBuffer VertexBuffer { get; set; } = null!;

    public GpuDataBuffer IndexBuffer { get; set; } = null!;

    public void Add(IDisposable item)
    {
        _items.Add(item);
    }

    public void Dispose()
    {
        _items.ForEach(item => item.Dispose());
        _items.Clear();
    }
}
