// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class AssetList
{
    private const int MaximumMessageCount = 100;

    private readonly SortedDictionary<string, Asset> _assets = new(StringComparer.Ordinal);
    private readonly List<string> _errors = [];
    private Asset[]? _failedFirst;

    public IReadOnlyCollection<Asset> Assets => _assets.Values;

    public IReadOnlyList<Asset> FailedFirst => _failedFirst ??= [.. _assets.Values.OrderBy(asset => asset.Status != AssetStatus.Failed)];

    public IReadOnlyList<string> Errors => _errors;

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
                foreach (var name in _assets.Keys.Where(name => name == e.Asset || name.StartsWith(e.Asset + '/', StringComparison.Ordinal)).ToArray())
                {
                    _assets.Remove(name);
                }

                break;

            case "ready":
                IsReady = true;
                break;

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
            var error = status == AssetStatus.Failed
                ? (e.Message ?? string.Empty).Replace(e.Path, Path.GetFileName(e.Path), StringComparison.Ordinal)
                : null;
            _assets[e.Asset] = new Asset(e.Asset, e.Path, status, error);
        }
    }

    internal sealed record Asset(
        string Name,
        string Path,
        AssetStatus Status,
        string? Error);
}
