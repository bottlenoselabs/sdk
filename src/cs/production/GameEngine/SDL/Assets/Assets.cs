// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;

namespace bottlenoselabs.SDL;

/// <summary>
///     The application's cooked assets: where they are, and, with hot reload, which ones changed while it runs.
/// </summary>
/// <remarks>
///     <para>
///         Assets are loaded by their path relative to <see cref="Directory" />, such as <c>Shaders/Sprite.frag</c> for a
///         shader. By default <see cref="Directory" /> is the <c>Assets</c> folder next to the application.
///     </para>
///     <para>
///         Hot reload: Debug builds of games made with <c>bottlenoselabs.Sdk.GameApp</c> load their assets straight from the
///         project's <c>Assets/Cooked</c> folder and watch it, so assets that Assetyard (<c>assetyard watch</c>) cooks again
///         while the game runs are reloaded at the start of the next frame.
///     </para>
/// </remarks>
[PublicAPI]
public sealed partial class Assets : Disposable
{
    /// <summary>
    ///     The <see cref="AssemblyMetadataAttribute" /> key that <c>bottlenoselabs.Sdk.GameApp</c> sets in Debug builds to the
    ///     project's <c>Assets/Cooked</c> folder.
    /// </summary>
    public const string CookedDirectoryMetadataKey = "bottlenoselabs.Assets.CookedDirectory";

    // Assetyard writes each cooked file through a file with this extension, then renames it
    private const string TemporaryExtension = ".assetyard-tmp";

    // Assetyard writes the files of one asset one after another; take changes once they've been quiet for this long
    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(100);

    // This is asked for in every frame, so not a new list each time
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

    /// <summary>
    ///     Occurs when a file in <see cref="Directory" /> changed, with hot reload: at the start of a frame, on the application's thread,
    ///     after the shaders are reloaded and before <see cref="Application.OnAssetChanged" />. For libraries that load assets.
    /// </summary>
    public event EventHandler<AssetChangedEventArgs>? Changed;

    /// <summary>
    ///     Gets the full path of the folder with the cooked assets.
    /// </summary>
    public string Directory { get; }

    /// <summary>
    ///     Gets a value indicating whether assets that change in <see cref="Directory" /> while the application runs are
    ///     reloaded.
    /// </summary>
    public bool IsHotReloadEnabled { get; }

    /// <summary>
    ///     Gets the full path of an asset file.
    /// </summary>
    /// <param name="path">The file's path relative to <see cref="Directory" />, such as <c>Shaders/Sprite.frag.json</c>.</param>
    /// <returns>The full path.</returns>
    public string GetFullPath(string path)
    {
        return Path.GetFullPath(Path.Combine(Directory, path));
    }

    /// <summary>
    ///     Takes the files that changed, once no file has changed for a moment, as paths relative to <see cref="Directory" />
    ///     with forward slashes; otherwise, returns an empty list. Called by <see cref="Application" /> at the start of a
    ///     frame.
    /// </summary>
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

    /// <inheritdoc />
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
