// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

#pragma warning disable CA2000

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

    public GpuDevice Device { get; }

    public string AssetPath { get; }

    public ImmutableArray<GpuModelPart> Parts => Source.Parts;

    public ImmutableArray<GpuModelAnimation> Animations => Source.Animations;

    public ImmutableArray<string> MorphTargets => _resources.MorphTargets;

    public int VertexCount => _resources.VertexCount;

    public int IndexCount => _resources.IndexCount;

    public GpuDataBuffer VertexBuffer => _resources.VertexBuffer;

    public GpuDataBuffer IndexBuffer => _resources.IndexBuffer;

    public Vector3 BoundsMin => Source.BoundsMin;

    public Vector3 BoundsMax => Source.BoundsMax;

    internal GltfModel Source => _resources.Source;

    public GpuModelPose CreatePose()
    {
        return new GpuModelPose(this);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            _assets.Changed -= OnAssetChanged;
            _resources.Dispose();
        }
    }

    private void OnAssetChanged(object? sender, AssetChangedEventArgs e)
    {
        if (e.Path != AssetPath || IsDisposed || Device.IsDisposed)
        {
            return;
        }

        var resourcesResult = GpuModelLoader.Load(Device, _assets, _logger, AssetPath);
        if (!resourcesResult.TryGetValue(out var resources))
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
