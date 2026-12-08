// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

// Disposing on all paths: the rule doesn't see that a model owns its buffers, and that they're only created when loading succeeds
#pragma warning disable CA2000

/// <summary>
///     A 3D model on the GPU, loaded with <see cref="GpuModelExtensions.TryLoadModel" />. Draw it with <see cref="GpuModelExtensions.BindModel" />, then
///     <see cref="GpuModelExtensions.DrawModelPart(GpuRenderPass, GpuModelPart, int)" /> for each of its <see cref="Parts" />.
/// </summary>
/// <remarks>
///     <para>Y is up, and faces are counterclockwise seen from their front, as in glTF.</para>
///     <para>
///         With hot reload, the model changes when its asset is cooked again: get <see cref="Parts" />, <see cref="Animations" /> and the buffers each time it's
///         drawn instead of keeping them.
///     </para>
/// </remarks>
[PublicAPI]
public sealed partial class GpuModel : Disposable
{
    private readonly Assets _assets;
    private readonly ILogger _logger;
    private GpuModelResources _resources;

    internal GpuModel(
        GpuDevice device,
        Assets assets,
        ILogger logger,
        string assetPath,
        GpuModelResources resources)
    {
        _assets = assets;
        _logger = logger;
        Device = device;
        AssetPath = assetPath;
        _resources = resources;
        _assets.Changed += OnAssetChanged;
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
    public ImmutableArray<GpuModelPart> Parts => Source.Parts;

    /// <summary>
    ///     Gets the animations. Play them with a pose, from <see cref="CreatePose" />.
    /// </summary>
    public ImmutableArray<GpuModelAnimation> Animations => Source.Animations;

    /// <summary>
    ///     Gets the names of the morph targets (Blender's shape keys): other shapes that objects can change into. Animations use them, and so
    ///     does <see cref="GpuModelPose.TrySetMorphTarget" />.
    /// </summary>
    public ImmutableArray<string> MorphTargets => _resources.MorphTargets;

    /// <summary>
    ///     Gets the number of vertices in <see cref="VertexBuffer" />.
    /// </summary>
    public int VertexCount => _resources.VertexCount;

    /// <summary>
    ///     Gets the number of indices in <see cref="IndexBuffer" />.
    /// </summary>
    public int IndexCount => _resources.IndexCount;

    /// <summary>
    ///     Gets the vertices of all parts, each a <see cref="GpuModelVertex" />.
    /// </summary>
    public GpuDataBuffer VertexBuffer => _resources.VertexBuffer;

    /// <summary>
    ///     Gets the indices of all parts, each 4 bytes.
    /// </summary>
    public GpuDataBuffer IndexBuffer => _resources.IndexBuffer;

    /// <summary>
    ///     Gets the lowest X, Y and Z of the model at rest.
    /// </summary>
    public Vector3 BoundsMin => Source.BoundsMin;

    /// <summary>
    ///     Gets the highest X, Y and Z of the model at rest.
    /// </summary>
    public Vector3 BoundsMax => Source.BoundsMax;

    internal GltfModel Source => _resources.Source;

    /// <summary>
    ///     Creates a pose, to draw the model animated. It starts at rest.
    /// </summary>
    /// <returns>The pose. Dispose it before the model's device.</returns>
    public GpuModelPose CreatePose()
    {
        return new GpuModelPose(this);
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // The buffers, textures and samplers have finalizers of their own
        if (isDisposing)
        {
            _assets.Changed -= OnAssetChanged;
            _resources.Dispose();
        }
    }

    private void OnAssetChanged(object? sender, AssetChangedEventArgs e)
    {
        // Another handler of the same change can have disposed the model
        if (e.Path != AssetPath || IsDisposed || Device.IsDisposed)
        {
            return;
        }

        if (!GpuModelLoader.TryLoad(Device, _assets, _logger, AssetPath, out var resources))
        {
            LogReloadFailed(_logger, AssetPath);
            return;
        }

        _resources.Dispose();
        _resources = resources;
        LogReloaded(_logger, AssetPath);
    }

    [LoggerMessage(LogEventId.ModelReloaded, LogLevel.Information, "Hot reload: reloaded the model {Path}")]
    private static partial void LogReloaded(ILogger logger, string path);

    [LoggerMessage(LogEventId.ModelReloadFailed, LogLevel.Error, "Hot reload: reloading the model {Path} failed; the previous one stays in use")]
    private static partial void LogReloadFailed(ILogger logger, string path);
}
