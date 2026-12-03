// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Cooks every asset, then each one again when its raw file changes, until Ctrl+C. A running game in Debug reloads what
///     changed.
/// </summary>
internal static class Watcher
{
    // Editors often save with several file events in a row; cook once they stop
    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(200);

    public static void Run(IReadOnlyList<AssetProject> projects, ShaderCross shaderCross)
    {
        Cooker.CookAll(projects, shaderCross);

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
                var watcher = new FileSystemWatcher(project.RawPath)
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
                watcher.Error += (_, e) => Log.Error($"Watching {project.RawPath} failed: {e.GetException().Message}");
                watcher.EnableRaisingEvents = true;
                watchers.Add(watcher);
                Log.Info($"Watching {project.RawPath}");
            }

            Log.Info("Press Ctrl+C to stop.");
            while (!stop.Wait(TimeSpan.FromMilliseconds(50)))
            {
                var batch = changes.TakeIfQuiet(QuietTime);
                if (batch != null)
                {
                    Cook(batch, shaderCross);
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

    private static void Cook(List<(AssetProject Project, string Path)> batch, ShaderCross shaderCross)
    {
        foreach (var (project, path) in batch.DistinctBy(change => change.Path))
        {
            if (Directory.Exists(path))
            {
                // A folder that was added or moved in: cook what's in it
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    Cooker.Cook(project, file, shaderCross);
                }
            }
            else if (File.Exists(path))
            {
                if (ShaderCooker.IsInclude(path))
                {
                    // Any shader in the project can include it
                    Cooker.CookShaders(project, shaderCross);
                }
                else if (ModelCooker.IsInclude(path))
                {
                    // Any model script in the project can include it
                    Cooker.CookModelScripts(project);
                }
                else
                {
                    Cooker.Cook(project, path, shaderCross);
                }
            }
            else
            {
                Cooker.DeleteCooked(project, path);
            }

            // Also when it was deleted, so the error says which models need it
            foreach (var script in ModelCooker.GetScriptsWithTexture(path))
            {
                ModelCooker.Cook(project, script);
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
