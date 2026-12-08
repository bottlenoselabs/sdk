// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Cooks assets from Assets/Raw into Assets/Cooked: shaders with <see cref="ShaderCooker" />, models with
///     <see cref="ModelCooker" />, fonts with <see cref="FontCooker" />, images with settings with <see cref="TextureCooker" />, and every
///     other file copied as it is, so Assets/Cooked always has everything the game loads.
/// </summary>
internal static class Cooker
{
    /// <summary>
    ///     Cooked files are written with this extension, then renamed, so a running game never reads a half-written file.
    /// </summary>
    public const string TemporaryExtension = ".assetyard-tmp";

    /// <summary>
    ///     Cooks every asset of <paramref name="projects" />, and returns whether they all cooked.
    /// </summary>
    public static bool CookAll(IReadOnlyList<AssetProject> projects, ShaderCross shaderCross)
    {
        var cookedCount = 0;
        var failedCount = 0;
        foreach (var project in projects)
        {
            var rawFiles = Directory.EnumerateFiles(project.RawPath, "*", SearchOption.AllDirectories)
                .Where(path => !IsInHiddenFolder(project, path))
                .ToList();
            // Each shader runs SDL_shadercross for each stage and format; several at once keep the computer busy
            Parallel.ForEach(rawFiles, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, rawPath =>
            {
                var result = Cook(project, rawPath, shaderCross);
                if (result == true)
                {
                    Interlocked.Increment(ref cookedCount);
                }
                else if (result == false)
                {
                    Interlocked.Increment(ref failedCount);
                }
            });
        }

        if (failedCount == 0)
        {
            Log.Info($"Cooked {cookedCount} asset(s).");
            return true;
        }

        Log.Error($"Cooked {cookedCount} asset(s); {failedCount} failed.");
        return false;
    }

    /// <summary>
    ///     Cooks every HLSL shader of <paramref name="project" />, after an include they may use changed.
    /// </summary>
    public static void CookShaders(AssetProject project, ShaderCross shaderCross)
    {
        var shaders = Directory.EnumerateFiles(project.RawPath, "*", SearchOption.AllDirectories)
            .Where(path => ShaderCooker.IsShader(path) && !ShaderCooker.IsCSharp(path) && !IsInHiddenFolder(project, path));
        Parallel.ForEach(shaders, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, shader =>
            ShaderCooker.Cook(project, shader, shaderCross));
    }

    /// <summary>
    ///     Cooks every model script of <paramref name="project" />, after C# they may include changed.
    /// </summary>
    public static void CookModelScripts(AssetProject project)
    {
        var scripts = Directory.EnumerateFiles(project.RawPath, "*", SearchOption.AllDirectories)
            .Where(path => ModelCooker.IsScript(path) && !IsInHiddenFolder(project, path));
        Parallel.ForEach(scripts, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, script =>
            ModelCooker.Cook(project, script));
    }

    /// <summary>
    ///     Cooks one raw file. Returns true when it cooked, false when it failed, and null when there was nothing to do: an
    ///     include, a font's or image's settings, a hidden or leftover file, or a cooked file that's already up to date.
    /// </summary>
    public static bool? Cook(
        AssetProject project,
        string rawPath,
        ShaderCross shaderCross)
    {
        if (AssetProject.IsHidden(rawPath) ||
            ShaderCooker.IsInclude(rawPath) ||
            ModelCooker.IsInclude(rawPath) ||
            ModelCooker.IsLeftover(rawPath) ||
            FontCooker.IsSettings(rawPath) ||
            TextureCooker.IsSettings(rawPath))
        {
            return null;
        }

        if (ShaderCooker.IsShader(rawPath))
        {
            return ShaderCooker.Cook(project, rawPath, shaderCross);
        }

        if (ModelCooker.IsModel(rawPath))
        {
            return ModelCooker.Cook(project, rawPath);
        }

        if (FontCooker.IsFont(rawPath))
        {
            return FontCooker.Cook(project, rawPath);
        }

        if (TextureCooker.HasSettings(rawPath))
        {
            return TextureCooker.Cook(project, rawPath);
        }

        // An image whose settings were deleted is copied again, in place of its texture
        var isTextureDeleted = TextureCooker.DeleteTexture(project, rawPath);
        return Copy(project, rawPath) || isTextureDeleted ? true : null;
    }

    /// <summary>
    ///     Deletes what a raw file or folder was cooked into, after it was deleted or renamed.
    /// </summary>
    public static void DeleteCooked(AssetProject project, string rawPath)
    {
        if (AssetProject.IsHidden(rawPath))
        {
            return;
        }

        if (ShaderCooker.IsShader(rawPath))
        {
            ShaderCooker.DeleteCooked(project, rawPath);
            return;
        }

        if (ModelCooker.IsModel(rawPath))
        {
            ModelCooker.DeleteCooked(project, rawPath);
            return;
        }

        if (FontCooker.IsFont(rawPath))
        {
            FontCooker.DeleteCooked(project, rawPath);
            return;
        }

        if (TextureCooker.IsImage(rawPath))
        {
            TextureCooker.DeleteCooked(project, rawPath);
            return;
        }

        var cookedPath = project.GetCookedPath(rawPath);
        if (File.Exists(cookedPath))
        {
            File.Delete(cookedPath);
            Log.Deleted(project, rawPath, "file was");
        }
        else if (Directory.Exists(cookedPath))
        {
            Directory.Delete(cookedPath, recursive: true);
            Log.Deleted(project, rawPath, "folder was");
        }
    }

    // Files with no cooker yet, such as images and sounds, are copied as they are. Skipped when the cooked copy has the same size
    // and time as the raw file, so starting assetyard watch doesn't make a running game reload every one
    private static bool Copy(AssetProject project, string rawPath)
    {
        var cookedPath = project.GetCookedPath(rawPath);
        var raw = new FileInfo(rawPath);
        var cooked = new FileInfo(cookedPath);
        if (cooked.Exists && cooked.Length == raw.Length && cooked.LastWriteTimeUtc == raw.LastWriteTimeUtc)
        {
            Log.Unchanged(project, rawPath, isOnlyJson: true);
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(cookedPath)!);
        var temporaryPath = cookedPath + TemporaryExtension;
        File.Copy(rawPath, temporaryPath, overwrite: true);
        File.SetLastWriteTimeUtc(temporaryPath, raw.LastWriteTimeUtc);
        File.Move(temporaryPath, cookedPath, overwrite: true);
        Log.Cooked(project, rawPath, project.Relative(cookedPath));
        return true;
    }

    private static bool IsInHiddenFolder(AssetProject project, string path)
    {
        return Path.GetRelativePath(project.RawPath, path).Split(Path.DirectorySeparatorChar).Any(part => part.StartsWith('.', StringComparison.Ordinal));
    }
}
