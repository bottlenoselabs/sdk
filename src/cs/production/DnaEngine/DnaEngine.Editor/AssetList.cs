// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.GameEngine.Editor;

// What Assetyard has said about each asset. Doesn't know the process or ImGui
internal sealed class AssetList
{
    private const int MaximumMessageCount = 100;

    private readonly SortedDictionary<string, Asset> _assets = new(StringComparer.Ordinal);
    private readonly List<string> _errors = [];
    private Asset[]? _failedFirst;

    // By name
    public IReadOnlyCollection<Asset> Assets => _assets.Values;

    // Those that failed first, and then by name. Kept until something changes, because it's shown in every frame
    public IReadOnlyList<Asset> FailedFirst => _failedFirst ??= [.. _assets.Values.OrderBy(asset => asset.Status != AssetStatus.Failed)];

    // What went wrong that isn't about one asset, such as Blender not being installed. The newest last
    public IReadOnlyList<string> Errors => _errors;

    // Whether every asset was cooked once
    public bool IsReady { get; private set; }

    public int FailedCount { get; private set; }

    public int CookingCount { get; private set; }

    public void Apply(AssetyardEvent e)
    {
        switch (e.Type)
        {
            case "cooking":
                Set(e, AssetStatus.Cooking);
                break;

            case "cooked" or "unchanged":
                Set(e, AssetStatus.Cooked);
                break;

            case "failed":
                Set(e, AssetStatus.Failed);
                break;

            case "deleted" when e.Asset != null:
                // A folder too, with everything in it
                foreach (var name in _assets.Keys.Where(name => name == e.Asset || name.StartsWith(e.Asset + '/', StringComparison.Ordinal)).ToArray())
                {
                    _assets.Remove(name);
                }

                break;

            case "ready":
                IsReady = true;
                break;

            // Only until everything is cooked: how many failed is in the list. Other messages are for a terminal
            case "message" when e.IsError && e.Message != null && !e.Message.StartsWith("Cooked ", StringComparison.Ordinal):
                AddError(e.Message);
                break;
        }

        _failedFirst = null;
        FailedCount = _assets.Values.Count(asset => asset.Status == AssetStatus.Failed);
        CookingCount = _assets.Values.Count(asset => asset.Status == AssetStatus.Cooking);
    }

    public void AddError(string message)
    {
        if (_errors.Count == MaximumMessageCount)
        {
            _errors.RemoveAt(0);
        }

        _errors.Add(message);
    }

    // For when Assetyard starts again: it says everything again
    public void Clear()
    {
        _assets.Clear();
        _failedFirst = null;
        _errors.Clear();
        IsReady = false;
        FailedCount = 0;
        CookingCount = 0;
    }

    private void Set(AssetyardEvent e, AssetStatus status)
    {
        if (e.Asset != null && e.Path != null)
        {
            // The name is next to it, so the error only needs the line: Sprite.hlsl:3:12
            var error = status == AssetStatus.Failed
                ? (e.Message ?? string.Empty).Replace(e.Path, Path.GetFileName(e.Path), StringComparison.Ordinal)
                : null;
            _assets[e.Asset] = new Asset(e.Asset, e.Path, status, error);
        }
    }

    // Name: relative to the Assets folder, such as Raw/Shaders/Sprite.hlsl. Path: the full path of the raw file
    internal sealed record Asset(
        string Name,
        string Path,
        AssetStatus Status,
        string? Error);
}
