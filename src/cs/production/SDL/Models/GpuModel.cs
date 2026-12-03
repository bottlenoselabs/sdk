// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL;

/// <summary>
///     A 3D model on the GPU, loaded with <see cref="GpuDevice.TryLoadModel" />. Draw it with <see cref="GpuRenderPass.BindModel" />, then
///     <see cref="GpuRenderPass.DrawModelPart" /> for each of its <see cref="Parts" />.
/// </summary>
/// <remarks>
///     <para>Y is up, and faces are counterclockwise seen from their front, as in glTF.</para>
///     <para>
///         With hot reload, the model changes when its asset is cooked again: get <see cref="Parts" /> and the buffers each time it's
///         drawn instead of keeping them.
///     </para>
/// </remarks>
[PublicAPI]
public sealed class GpuModel : Disposable
{
    internal GpuModel(GpuDevice device, string assetPath, GltfModel source, GpuDataBuffer vertexBuffer, GpuDataBuffer indexBuffer)
    {
        Device = device;
        AssetPath = assetPath;
        VertexBuffer = vertexBuffer;
        IndexBuffer = indexBuffer;
        Parts = source.Parts;
        BoundsMin = source.BoundsMin;
        BoundsMax = source.BoundsMax;
    }

    /// <summary>
    ///     Gets the device the model is on.
    /// </summary>
    public GpuDevice Device { get; }

    /// <summary>
    ///     Gets the path the model was loaded from, relative to <see cref="Assets.Directory" />.
    /// </summary>
    public string AssetPath { get; }

    /// <summary>
    ///     Gets the parts.
    /// </summary>
    public ImmutableArray<GpuModelPart> Parts { get; private set; }

    /// <summary>
    ///     Gets the vertices of all parts, each a <see cref="GpuModelVertex" />.
    /// </summary>
    public GpuDataBuffer VertexBuffer { get; private set; }

    /// <summary>
    ///     Gets the indices of all parts, each 4 bytes.
    /// </summary>
    public GpuDataBuffer IndexBuffer { get; private set; }

    /// <summary>
    ///     Gets the lowest X, Y and Z of the model.
    /// </summary>
    public Vector3 BoundsMin { get; private set; }

    /// <summary>
    ///     Gets the highest X, Y and Z of the model.
    /// </summary>
    public Vector3 BoundsMax { get; private set; }

    internal void Replace(GltfModel source, GpuDataBuffer vertexBuffer, GpuDataBuffer indexBuffer)
    {
        // SDL frees a released buffer once the GPU is done with it
        VertexBuffer.Dispose();
        IndexBuffer.Dispose();
        VertexBuffer = vertexBuffer;
        IndexBuffer = indexBuffer;
        Parts = source.Parts;
        BoundsMin = source.BoundsMin;
        BoundsMax = source.BoundsMax;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // The buffers have finalizers of their own
        if (isDisposing)
        {
            Device.UntrackAsset(this);
            VertexBuffer.Dispose();
            IndexBuffer.Dispose();
        }
    }
}
