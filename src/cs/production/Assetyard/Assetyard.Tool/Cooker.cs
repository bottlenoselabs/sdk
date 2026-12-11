// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

internal static class Cooker
{
    public const string TemporaryExtension = ".assetyard-tmp";

    public static bool CookAll(IReadOnlyList<AssetProject> projects, ShaderCross shaderCross)
    {
        var cookedCount = 0;
        var failedCount = 0;
        foreach (var project in projects)
        {
            var rawFiles = Directory.EnumerateFiles(project.RawPath, "*", SearchOption.AllDirectories)
                .Where(path => !IsInHiddenFolder(project, path))
                .ToList();
            var texts = TextsCooker.Cook(project);
            cookedCount += texts.Cooked;
            failedCount += texts.Failed;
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

    public static void CookShaders(AssetProject project, ShaderCross shaderCross)
    {
        var shaders = Directory.EnumerateFiles(project.RawPath, "*", SearchOption.AllDirectories)
            .Where(path => ShaderCooker.IsShader(path) && !ShaderCooker.IsCSharp(path) && !IsInHiddenFolder(project, path));
        Parallel.ForEach(shaders, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, shader =>
            ShaderCooker.Cook(project, shader, shaderCross));
    }

    public static void CookModelScripts(AssetProject project)
    {
        var scripts = Directory.EnumerateFiles(project.RawPath, "*", SearchOption.AllDirectories)
            .Where(path => ModelCooker.IsScript(path) && !IsInHiddenFolder(project, path));
        Parallel.ForEach(scripts, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, script =>
            ModelCooker.Cook(project, script));
    }

    public static bool? Cook(
        AssetProject project,
        string rawPath,
        ShaderCross shaderCross)
    {
        if (AssetProject.IsHidden(rawPath) ||
            TextsCooker.IsTexts(project, rawPath) ||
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

        var isTextureDeleted = TextureCooker.DeleteTexture(project, rawPath);
        return Copy(project, rawPath) || isTextureDeleted ? true : null;
    }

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
