// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     A game project's asset folders: <c>AssetSources</c>, where the sources are, and <c>Assets</c>, where they're built to.
/// </summary>
internal sealed class AssetProject
{
    public const string SourcesFolderName = "AssetSources";
    public const string OutputFolderName = "Assets";

    // Folders that never hold a game's asset sources, and can be large
    private static readonly HashSet<string> SkippedFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "artifacts", "bin", "obj", "node_modules", "nupkg", ".packages"
    };

    private AssetProject(string sourcesPath, string outputPath)
    {
        SourcesPath = sourcesPath;
        OutputPath = outputPath;
    }

    /// <summary>
    ///     Gets the full path of the AssetSources folder.
    /// </summary>
    public string SourcesPath { get; }

    /// <summary>
    ///     Gets the full path of the Assets folder next to it.
    /// </summary>
    public string OutputPath { get; }

    /// <summary>
    ///     Finds every AssetSources folder in <paramref name="folder" />, or below it.
    /// </summary>
    public static List<AssetProject> FindAll(string folder)
    {
        var projects = new List<AssetProject>();
        var pending = new Stack<string>();
        pending.Push(folder);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            var sources = Path.Combine(current, SourcesFolderName);
            if (Directory.Exists(sources))
            {
                projects.Add(new AssetProject(sources, Path.Combine(current, OutputFolderName)));
                continue;
            }

            foreach (var child in Directory.EnumerateDirectories(current))
            {
                if (!SkippedFolderNames.Contains(Path.GetFileName(child)))
                {
                    pending.Push(child);
                }
            }
        }

        projects.Sort((a, b) => string.CompareOrdinal(a.SourcesPath, b.SourcesPath));
        return projects;
    }

    /// <summary>
    ///     Gets the path in the Assets folder that matches <paramref name="sourcePath" /> in the AssetSources folder.
    /// </summary>
    public string GetOutputPath(string sourcePath)
    {
        return Path.Combine(OutputPath, Path.GetRelativePath(SourcesPath, sourcePath));
    }
}
