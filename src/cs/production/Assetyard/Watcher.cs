// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Builds every asset, then each one again when its source changes, until Ctrl+C. A running game in Debug reloads what
///     changed.
/// </summary>
internal static class Watcher
{
    // Editors often save with several file events in a row; build once they stop
    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(200);

    public static void Run(IReadOnlyList<AssetProject> projects, ShaderCross shaderCross)
    {
        Builder.BuildAll(projects, shaderCross);

        // Stop on Ctrl+C (SIGINT), and on SIGTERM, which terminals and tools use to stop a process
        using var stop = new ManualResetEventSlim();
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        void Stop(PosixSignalContext context)
        {
            context.Cancel = true;
            stop.Set();
        }

        var changes = new Changes();
        var watchers = new List<FileSystemWatcher>();
        try
        {
            foreach (var project in projects)
            {
                var watcher = new FileSystemWatcher(project.SourcesPath)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
                };
                watcher.Changed += (_, e) => changes.Add(project, e.FullPath);
                watcher.Created += (_, e) => changes.Add(project, e.FullPath);
                watcher.Deleted += (_, e) => changes.Add(project, e.FullPath);
                watcher.Renamed += (_, e) =>
                {
                    changes.Add(project, e.OldFullPath);
                    changes.Add(project, e.FullPath);
                };
                watcher.Error += (_, e) => Log.Error($"Watching {project.SourcesPath} failed: {e.GetException().Message}");
                watcher.EnableRaisingEvents = true;
                watchers.Add(watcher);
                Log.Info($"Watching {project.SourcesPath}");
            }

            Log.Info("Press Ctrl+C to stop.");
            while (!stop.Wait(TimeSpan.FromMilliseconds(50)))
            {
                var batch = changes.TakeIfQuiet(QuietTime);
                if (batch != null)
                {
                    Build(batch, shaderCross);
                }
            }
        }
        finally
        {
            foreach (var watcher in watchers)
            {
                watcher.Dispose();
            }
        }
    }

    private static void Build(List<(AssetProject Project, string Path)> batch, ShaderCross shaderCross)
    {
        // A changed include can be used by any shader in its project: rebuild them all, once
        var projectsToRebuild = batch.Where(change => ShaderBuilder.IsInclude(change.Path)).Select(change => change.Project).Distinct().ToList();
        foreach (var project in projectsToRebuild)
        {
            Builder.BuildAll([project], shaderCross);
        }

        foreach (var (project, path) in batch.DistinctBy(change => change.Path))
        {
            if (projectsToRebuild.Contains(project) || !ShaderBuilder.IsShader(path))
            {
                continue;
            }

            if (File.Exists(path))
            {
                ShaderBuilder.Build(project, path, shaderCross);
            }
            else
            {
                ShaderBuilder.DeleteOutputs(project, path);
            }
        }
    }

    /// <summary>
    ///     Changed paths, collected from the file system watchers' threads, and when the last one came in.
    /// </summary>
    private sealed class Changes
    {
        private readonly Lock _lock = new();
        private readonly List<(AssetProject Project, string Path)> _paths = [];
        private DateTime _lastChangeTime;

        public void Add(AssetProject project, string path)
        {
            lock (_lock)
            {
                _paths.Add((project, path));
                _lastChangeTime = DateTime.UtcNow;
            }
        }

        public List<(AssetProject Project, string Path)>? TakeIfQuiet(TimeSpan quietTime)
        {
            lock (_lock)
            {
                if (_paths.Count == 0 || DateTime.UtcNow - _lastChangeTime < quietTime)
                {
                    return null;
                }

                var batch = _paths.ToList();
                _paths.Clear();
                return batch;
            }
        }
    }
}
