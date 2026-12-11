// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed partial class GpuModelData
{
    private readonly Assets? _assets;
    private readonly ILogger _logger;
    private readonly List<IDisposable> _resources = [];
    private bool _isWatching;

    public GpuModelData(
        GpuDevice device,
        Assets? assets,
        ILogger logger,
        string assetPath,
        GltfModel source)
    {
        Device = device;
        _assets = assets;
        _logger = logger;
        AssetPath = assetPath;
        Rig = GltfRig.Create(source);
        BoundsMin = source.BoundsMin;
        BoundsMax = source.BoundsMax;
        VertexCount = source.VertexArrays.Sum(vertices => vertices.Length);
        IndexCount = source.IndexArrays.Sum(indices => indices.Length);
    }

    public GpuDevice Device { get; }

    public string AssetPath { get; }

    public GltfRig Rig { get; }

    public GpuModel Model { get; private set; }

    public GpuModelPose RestPose { get; set; }

    public GpuModelPart[] Parts { get; set; } = [];

    public GpuModelMaterial[] Materials { get; set; } = [];

    public GpuModelAnimation[] Animations { get; private set; } = [];

    public Vector3 BoundsMin { get; }

    public Vector3 BoundsMax { get; }

    public int VertexCount { get; }

    public int IndexCount { get; }

    public GpuDataBuffer VertexBuffer { get; set; } = null!;

    public GpuDataBuffer IndexBuffer { get; set; } = null!;

    public void Add(IDisposable resource)
    {
        _resources.Add(resource);
    }

    public void Attach(GpuModel model)
    {
        Model = model;
        var animations = new GpuModelAnimation[Rig.Animations.Length];
        for (var i = 0; i < animations.Length; i++)
        {
            animations[i] = new GpuModelAnimation(model, i, Rig.Animations[i].Duration);
        }

        Animations = animations;
        if (_assets != null && !_isWatching)
        {
            _assets.Changed += OnAssetChanged;
            _isWatching = true;
        }
    }

    public void Release()
    {
        if (_isWatching)
        {
            _assets!.Changed -= OnAssetChanged;
            _isWatching = false;
        }

        _resources.ForEach(resource => resource.Dispose());
        _resources.Clear();
    }

    private void OnAssetChanged(object? sender, AssetChangedEventArgs e)
    {
        if (e.Path != AssetPath || Device.IsDisposed || !GpuModelStore.TryGet(Model, out var current) || current != this)
        {
            return;
        }

        var dataResult = GpuModelLoader.Load(Device, _assets!, _logger, AssetPath);
        if (!dataResult.TryGetValue(out var data))
        {
            LogReloadFailed(_logger, AssetPath);
            return;
        }

        GpuModelStore.Replace(Model, data);
        LogReloaded(_logger, AssetPath);
    }

    [LoggerMessage(LogEventId.ModelReloaded, LogLevel.Information, "Hot reload: reloaded the model {Path}")]
    private static partial void LogReloaded(ILogger logger, string path);

    [LoggerMessage(LogEventId.ModelReloadFailed, LogLevel.Error, "Hot reload: reloading the model {Path} failed; the previous one stays in use")]
    private static partial void LogReloadFailed(ILogger logger, string path);
}
