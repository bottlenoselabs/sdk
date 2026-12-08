// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Cooks every asset, then each one again when its raw file changes, until Ctrl+C. A running game in Debug reloads what
///     changed.
/// </summary>
internal static class Watcher
{
    // Editors often save with several file events in a row; cook once they stop
    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(200);

    /// <summary>
    ///     Cooks and watches until it's stopped. Returns false if another Assetyard already watches one of the projects.
    /// </summary>
    public static bool Run(IReadOnlyList<AssetProject> projects, ShaderCross shaderCross)
    {
        var locks = new List<FileStream>();
        try
        {
            foreach (var project in projects)
            {
                var projectLock = TryLock(project);
                if (projectLock == null)
                {
                    Log.Error($"Another Assetyard is already watching {project.RawPath}.");
                    return false;
                }

                locks.Add(projectLock);
            }

            Watch(projects, shaderCross);
            return true;
        }
        finally
        {
            foreach (var projectLock in locks)
            {
                projectLock.Dispose();
            }
        }
    }

    // Two would cook each change twice, into the same temporary files. The operating system lets go of the file when the process ends,
    // however it does. Not in the Assets folder, where it would be one more file to ignore
    private static FileStream? TryLock(AssetProject project)
    {
        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(project.RawPath)))[..16];
        try
        {
            return new FileStream(
                Path.Combine(Path.GetTempPath(), $"assetyard-{name}.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void Watch(IReadOnlyList<AssetProject> projects, ShaderCross shaderCross)
    {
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
        if (Log.IsJson)
        {
            // On a thread of its own, which doesn't keep the process running: reading blocks
            new Thread(() => ReadRequests(projects, changes, stop)) { IsBackground = true }.Start();
        }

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

            // After the watchers are there, so a file that's saved while everything cooks is cooked again
            Cooker.CookAll(projects, shaderCross);
            if (Log.IsJson)
            {
                Log.Ready();
            }
            else
            {
                Log.Info("Press Ctrl+C to stop.");
            }

            while (!stop.Wait(TimeSpan.FromMilliseconds(50)))
            {
                var batch = changes.TakeIfQuiet(QuietTime);
                if (batch != null)
                {
                    Cook(batch, shaderCross);
                }

                // Also those outside of Assets/Raw, which nothing else watches, such as a struct that the game has too
                foreach (var shader in ShaderCooker.GetShadersWithChangedIncludes())
                {
                    Cooker.Cook(projects.First(project => shader.StartsWith(project.RawPath, StringComparison.Ordinal)), shader, shaderCross);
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

    private static void ReadRequests(
        IReadOnlyList<AssetProject> projects,
        Changes changes,
        ManualResetEventSlim stop)
    {
        while (Console.In.ReadLine() is { } line)
        {
            try
            {
                var path = JsonSerializer.Deserialize(line, LogJsonContext.Default.CookRequest)?.Path;
                var project = projects.FirstOrDefault(project =>
                    path != null && path.StartsWith(project.RawPath + Path.DirectorySeparatorChar, StringComparison.Ordinal));
                if (project != null)
                {
                    changes.Add(project, path!);
                }
                else
                {
                    Log.Error($"Not a raw file that's being watched: {path}");
                }
            }
            catch (JsonException e)
            {
                Log.Error($"Not a request: {e.Message}");
            }
        }

        // Whoever started this is gone
        stop.Set();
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
                else if (FontCooker.IsSettings(path))
                {
                    CookFontOfSettings(project, path, shaderCross);
                }
                else if (TextureCooker.IsSettings(path))
                {
                    CookImageOfSettings(project, path, shaderCross);
                }
                else
                {
                    Cooker.Cook(project, path, shaderCross);
                }
            }
            else if (FontCooker.IsSettings(path))
            {
                // Without its settings, the font has only the characters every font has
                CookFontOfSettings(project, path, shaderCross);
            }
            else if (TextureCooker.IsSettings(path))
            {
                // Without its settings, the image is copied as it is
                CookImageOfSettings(project, path, shaderCross);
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

    private static void CookFontOfSettings(
        AssetProject project,
        string settingsPath,
        ShaderCross shaderCross)
    {
        var font = FontCooker.GetFontOfSettings(settingsPath);
        if (font != null)
        {
            Cooker.Cook(project, font, shaderCross);
        }
    }

    private static void CookImageOfSettings(
        AssetProject project,
        string settingsPath,
        ShaderCross shaderCross)
    {
        var image = TextureCooker.GetImageOfSettings(settingsPath);
        if (image != null)
        {
            Cooker.Cook(project, image, shaderCross);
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
