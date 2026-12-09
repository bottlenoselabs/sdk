// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

internal sealed class AssetProject
{
    public const string AssetsFolderName = "Assets";
    public const string RawFolderName = "Raw";
    public const string CookedFolderName = "Cooked";

    private static readonly HashSet<string> SkippedFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "artifacts", "bin", "obj", "node_modules", "nupkg", ".packages"
    };

    private AssetProject(string assetsPath)
    {
        RawPath = Path.Combine(assetsPath, RawFolderName);
        CookedPath = Path.Combine(assetsPath, CookedFolderName);
    }

    public string RawPath { get; }

    public string CookedPath { get; }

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

    public string GetCookedPath(string rawPath)
    {
        return Path.Combine(CookedPath, Path.GetRelativePath(RawPath, rawPath));
    }

    public string Relative(string path)
    {
        return Path.GetRelativePath(Path.GetDirectoryName(RawPath)!, path);
    }

    public static bool IsHidden(string path)
    {
        return Path.GetFileName(path).StartsWith('.', StringComparison.Ordinal);
    }
}
