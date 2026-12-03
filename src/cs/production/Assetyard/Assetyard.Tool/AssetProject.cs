// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     A game project's assets folder: <c>Assets/Raw</c>, the sources, cooked into <c>Assets/Cooked</c> with the same folders and
///     file names.
/// </summary>
internal sealed class AssetProject
{
    public const string AssetsFolderName = "Assets";
    public const string RawFolderName = "Raw";
    public const string CookedFolderName = "Cooked";

    // Folders that never hold a game's assets, and can be large
    private static readonly HashSet<string> SkippedFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "artifacts", "bin", "obj", "node_modules", "nupkg", ".packages"
    };

    private AssetProject(string assetsPath)
    {
        RawPath = Path.Combine(assetsPath, RawFolderName);
        CookedPath = Path.Combine(assetsPath, CookedFolderName);
    }

    /// <summary>
    ///     Gets the full path of the Assets/Raw folder.
    /// </summary>
    public string RawPath { get; }

    /// <summary>
    ///     Gets the full path of the Assets/Cooked folder.
    /// </summary>
    public string CookedPath { get; }

    /// <summary>
    ///     Finds every Assets folder with a Raw folder in it, in <paramref name="folder" /> or below it.
    /// </summary>
    public static List<AssetProject> FindAll(string folder)
    {
        var projects = new List<AssetProject>();
        var pending = new Stack<string>();
        pending.Push(folder);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            var raw = Path.Combine(current, AssetsFolderName, RawFolderName);
            if (Directory.Exists(raw))
            {
                projects.Add(new AssetProject(Path.Combine(current, AssetsFolderName)));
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

        projects.Sort((a, b) => string.CompareOrdinal(a.RawPath, b.RawPath));
        return projects;
    }

    /// <summary>
    ///     Gets the path in Assets/Cooked that matches <paramref name="rawPath" /> in Assets/Raw.
    /// </summary>
    public string GetCookedPath(string rawPath)
    {
        return Path.Combine(CookedPath, Path.GetRelativePath(RawPath, rawPath));
    }

    /// <summary>
    ///     Gets <paramref name="path" /> relative to the Assets folder, for messages: <c>Raw/Shaders/Sprite.frag.hlsl</c>.
    /// </summary>
    public string Relative(string path)
    {
        return Path.GetRelativePath(Path.GetDirectoryName(RawPath)!, path);
    }

    /// <summary>
    ///     Gets whether <paramref name="path" /> is hidden: editors and tools save through hidden temporary files, such as
    ///     <c>.Sprite.frag.hlsl.swp</c> or <c>.!31993!Sprite.frag.hlsl</c>, and these are never assets.
    /// </summary>
    public static bool IsHidden(string path)
    {
        return Path.GetFileName(path).StartsWith('.', StringComparison.Ordinal);
    }
}
