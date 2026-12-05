// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;

namespace bottlenoselabs.GameEngine.Editor;

// How to run Assetyard, as its README says to install it
internal static class AssetyardCommand
{
    private const string PackageId = "bottlenoselabs.assetyard";

    // The version that the game's repository pins, or else the one that's installed on the computer
    public static string[] Find(string projectFolder)
    {
        for (var folder = new DirectoryInfo(projectFolder); folder != null; folder = folder.Parent)
        {
            string[] manifests =
            [
                Path.Combine(folder.FullName, ".config", "dotnet-tools.json"),
                Path.Combine(folder.FullName, "dotnet-tools.json")
            ];
            if (manifests.Any(HasAssetyard))
            {
                return ["dotnet", "assetyard"];
            }
        }

        return ["assetyard"];
    }

    private static bool HasAssetyard(string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(manifestPath));
            return document.RootElement.TryGetProperty("tools", out var tools) &&
                   tools.EnumerateObject().Any(tool => tool.Name.Equals(PackageId, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return false; // `dotnet assetyard` would say what's wrong with it, but the one on the computer can still work
        }
    }
}
