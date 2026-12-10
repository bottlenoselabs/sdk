// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed partial class Assets : Disposable
{
    public const string CookedDirectoryMetadataKey = "bottlenoselabs.Assets.CookedDirectory";

    private const string TemporaryExtension = ".assetyard-tmp";

    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(100);

    private static readonly List<string> NoChanges = [];

    private readonly ILogger<Assets> _logger;
    private readonly FileSystemWatcher? _watcher;
    private readonly ConcurrentDictionary<string, byte> _changedPaths = new(StringComparer.Ordinal);
    private long _lastChangeTimestamp;

    internal Assets(ILogger<Assets> logger, ApplicationOptions options)
    {
        _logger = logger;

        var cookedDirectory = GetCookedDirectoryFromMetadata();
        Directory = Path.GetFullPath(options.AssetsDirectory ?? cookedDirectory ?? Path.Combine(AppContext.BaseDirectory, "Assets"));
        IsHotReloadEnabled = options.IsEnabledAssetHotReload ?? (options.AssetsDirectory == null && cookedDirectory != null);

        if (IsHotReloadEnabled && System.IO.Directory.Exists(Directory))
        {
            _watcher = new FileSystemWatcher(Directory)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite
            };
            _watcher.Changed += (_, e) => AddChange(e.FullPath);
            _watcher.Created += (_, e) => AddChange(e.FullPath);
            _watcher.Renamed += (_, e) => AddChange(e.FullPath);
            _watcher.Error += (_, e) => LogWatchFailed(e.GetException().Message);
            _watcher.EnableRaisingEvents = true;
            LogWatching(Directory);
        }
    }

    public event EventHandler<AssetChangedEventArgs>? Changed;

    public string Directory { get; }

    public bool IsHotReloadEnabled { get; }

    public string GetFullPath(string path)
    {
        return Path.GetFullPath(Path.Combine(Directory, path));
    }

    public static CookedTexture? ReadCookedTexture(
        ReadOnlyMemory<byte> bytes,
        GpuTextureFormatSupport formats,
        out string? error)
    {
        return TextureFile.TryRead(bytes, out var file, out error) ? CookedTexture.Create(file, formats) : null;
    }

    public byte[]? ReadFile(string path, out string? error)
    {
        ArgumentNullException.ThrowIfNull(path);
        try
        {
            error = null;
            return File.ReadAllBytes(GetFullPath(path));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            error = $"{exception.Message} Cook the assets with Assetyard: assetyard cook";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = exception.Message;
        }

        return null;
    }

    internal List<string> TakeChanges()
    {
        if (_changedPaths.IsEmpty || Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastChangeTimestamp)) < QuietTime)
        {
            return NoChanges;
        }

        var changes = new List<string>();
        foreach (var path in _changedPaths.Keys)
        {
            if (_changedPaths.TryRemove(path, out _))
            {
                changes.Add(path);
            }
        }

        changes.Sort(StringComparer.Ordinal);
        return changes;
    }

    internal void RaiseChanged(string path)
    {
        Changed?.Invoke(this, new AssetChangedEventArgs(path));
    }

    protected override void Dispose(bool isDisposing)
    {
        _watcher?.Dispose();
    }

    private static string? GetCookedDirectoryFromMetadata()
    {
        var entryAssembly = Assembly.GetEntryAssembly();
        if (entryAssembly == null)
        {
            return null;
        }

        foreach (var attribute in entryAssembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (attribute.Key == CookedDirectoryMetadataKey && System.IO.Directory.Exists(attribute.Value))
            {
                return attribute.Value;
            }
        }

        return null;
    }

    private void AddChange(string fullPath)
    {
        if (fullPath.EndsWith(TemporaryExtension, StringComparison.Ordinal) || System.IO.Directory.Exists(fullPath))
        {
            return;
        }

        var path = Path.GetRelativePath(Directory, fullPath).Replace('\\', '/');
        _changedPaths[path] = 0;
        Interlocked.Exchange(ref _lastChangeTimestamp, Stopwatch.GetTimestamp());
    }

    [LoggerMessage(LogEventId.AssetsWatching, LogLevel.Information, "Hot reload: watching {Directory} for assets cooked again")]
    private partial void LogWatching(string directory);

    [LoggerMessage(LogEventId.AssetsWatchFailed, LogLevel.Warning, "Hot reload: watching assets failed: {Message}")]
    private partial void LogWatchFailed(string message);
}
