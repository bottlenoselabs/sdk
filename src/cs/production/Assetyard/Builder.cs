// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Builds every asset of some projects.
/// </summary>
internal static class Builder
{
    /// <summary>
    ///     Builds every asset, and returns whether they all built.
    /// </summary>
    public static bool BuildAll(IReadOnlyList<AssetProject> projects, ShaderCross shaderCross)
    {
        var builtCount = 0;
        var failedCount = 0;
        foreach (var project in projects)
        {
            var shaders = Directory.EnumerateFiles(project.SourcesPath, "*" + ShaderBuilder.SourceExtension, SearchOption.AllDirectories)
                .Where(ShaderBuilder.IsShader)
                .ToList();
            // Each shader runs SDL_shadercross once per output; several shaders at once keep the computer busy
            Parallel.ForEach(shaders, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, shader =>
            {
                if (ShaderBuilder.Build(project, shader, shaderCross))
                {
                    Interlocked.Increment(ref builtCount);
                }
                else
                {
                    Interlocked.Increment(ref failedCount);
                }
            });
        }

        if (failedCount == 0)
        {
            Log.Info($"Built {builtCount} asset(s).");
            return true;
        }

        Log.Error($"Built {builtCount} asset(s); {failedCount} failed.");
        return false;
    }
}
