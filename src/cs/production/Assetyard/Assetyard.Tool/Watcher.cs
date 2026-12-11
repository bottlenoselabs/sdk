// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace bottlenoselabs.Assetyard;

internal static class Watcher
{
    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(200);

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

        stop.Set();
    }

    private static void Cook(List<(AssetProject Project, string Path)> batch, ShaderCross shaderCross)
    {
        var projectsWithTexts = new List<AssetProject>();
        foreach (var (project, path) in batch.DistinctBy(change => change.Path))
        {
            if (TextsCooker.IsTexts(project, path) || string.Equals(path, TextsCooker.GetRawDirectory(project), StringComparison.Ordinal))
            {
                if (!projectsWithTexts.Contains(project))
                {
                    projectsWithTexts.Add(project);
                }

                continue;
            }

            if (Directory.Exists(path))
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    Cooker.Cook(project, file, shaderCross);
                }
            }
            else if (File.Exists(path))
            {
                if (ShaderCooker.IsInclude(path))
                {
                    Cooker.CookShaders(project, shaderCross);
                }
                else if (ModelCooker.IsInclude(path))
                {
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
                CookFontOfSettings(project, path, shaderCross);
            }
            else if (TextureCooker.IsSettings(path))
            {
                CookImageOfSettings(project, path, shaderCross);
            }
            else
            {
                Cooker.DeleteCooked(project, path);
            }

            foreach (var script in ModelCooker.GetScriptsWithTexture(path))
            {
                ModelCooker.Cook(project, script);
            }
        }

        foreach (var project in projectsWithTexts)
        {
            CookTexts(project, shaderCross);
        }
    }

    private static void CookTexts(AssetProject project, ShaderCross shaderCross)
    {
        var (_, _, changedLanguages) = TextsCooker.Cook(project);
        if (changedLanguages.Count == 0)
        {
            return;
        }

        var fonts = Directory.EnumerateFiles(project.RawPath, "*", SearchOption.AllDirectories)
            .Where(path => FontCooker.IsFont(path) && FontCooker.UsesTexts(path, changedLanguages));
        foreach (var font in fonts)
        {
            Cooker.Cook(project, font, shaderCross);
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
