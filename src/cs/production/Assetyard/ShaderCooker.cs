// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using System.Text.RegularExpressions;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Cooks HLSL shaders: <c>&lt;name&gt;.&lt;stage&gt;.hlsl</c> to <c>.spv</c> (Vulkan), <c>.msl</c> (Metal), <c>.dxil</c>
///     (Direct3D 12), and <c>.json</c>, the resource counts SDL needs to create the shader.
/// </summary>
internal static partial class ShaderCooker
{
    private const string ShaderExtension = ".hlsl";
    private const string IncludeExtension = ".hlsli";

    // Written in this order: the .json last, so when it changes, the other three are already in place
    private static readonly (string Extension, string Format)[] Outputs =
        [(".spv", "SPIRV"), (".msl", "MSL"), (".dxil", "DXIL"), (".json", "JSON")];

    /// <summary>
    ///     Gets whether <paramref name="path" /> is a shader: an .hlsl file named after its stage.
    /// </summary>
    public static bool IsShader(string path)
    {
        return GetStage(path) != null;
    }

    /// <summary>
    ///     Gets whether <paramref name="path" /> is HLSL that shaders include, so it isn't cooked itself: an .hlsli file, or an
    ///     .hlsl file not named after a stage.
    /// </summary>
    public static bool IsInclude(string path)
    {
        return !AssetProject.IsHidden(path) &&
               (path.EndsWith(IncludeExtension, StringComparison.OrdinalIgnoreCase) ||
                (path.EndsWith(ShaderExtension, StringComparison.OrdinalIgnoreCase) && !IsShader(path)));
    }

    /// <summary>
    ///     Cooks a shader. On an error, logs it and leaves the shader's previous cooked files as they were.
    /// </summary>
    public static bool Cook(AssetProject project, string rawPath, ShaderCross shaderCross)
    {
        var stage = GetStage(rawPath)!;
        var cookedBase = CookedBase(project, rawPath);
        Directory.CreateDirectory(Path.GetDirectoryName(cookedBase)!);

        foreach (var (extension, format) in Outputs)
        {
            string[] arguments =
            [
                rawPath,
                "--source", "HLSL",
                "--dest", format,
                "--stage", stage,
                "--entrypoint", "main",
                // SDL_shadercross takes one include folder, and gives the compiler the source without its path: the shader's own
                // folder, so #include paths are relative to the shader, as in C
                "--include", Path.GetDirectoryName(rawPath)!,
                "--output", cookedBase + extension + Cooker.TemporaryExtension
            ];
            var (isSuccess, errors) = shaderCross.Run(arguments);
            if (!isSuccess)
            {
                foreach (var (temporaryExtension, _) in Outputs)
                {
                    File.Delete(cookedBase + temporaryExtension + Cooker.TemporaryExtension);
                }

                Log.Error($"{project.Relative(rawPath)}: failed\n{CleanErrors(errors, rawPath)}");
                return false;
            }
        }

        foreach (var (extension, _) in Outputs)
        {
            File.Move(cookedBase + extension + Cooker.TemporaryExtension, cookedBase + extension, overwrite: true);
        }

        Log.Info($"{project.Relative(rawPath)} -> {project.Relative(cookedBase)}.spv, .msl, .dxil, .json");
        return true;
    }

    /// <summary>
    ///     Deletes a shader's cooked files, after its raw file was deleted or renamed.
    /// </summary>
    public static void DeleteCooked(AssetProject project, string rawPath)
    {
        var cookedBase = CookedBase(project, rawPath);
        var deletedCount = 0;
        foreach (var (extension, _) in Outputs)
        {
            if (File.Exists(cookedBase + extension))
            {
                File.Delete(cookedBase + extension);
                deletedCount++;
            }
        }

        if (deletedCount > 0)
        {
            Log.Info($"{project.Relative(rawPath)}: deleted, so its cooked files were too");
        }
    }

    private static string? GetStage(string path)
    {
        if (!path.EndsWith(ShaderExtension, StringComparison.OrdinalIgnoreCase) || AssetProject.IsHidden(path))
        {
            return null;
        }

        var name = Path.GetFileNameWithoutExtension(path);
        return Path.GetExtension(name).ToUpperInvariant() switch
        {
            ".VERT" => "vertex",
            ".FRAG" => "fragment",
            ".COMP" => "compute",
            _ => null
        };
    }

    // Assets/Cooked/Shaders/Sprite.frag for Assets/Raw/Shaders/Sprite.frag.hlsl
    private static string CookedBase(AssetProject project, string rawPath)
    {
        var cooked = project.GetCookedPath(rawPath);
        return cooked[..^ShaderExtension.Length];
    }

    // SDL_shadercross logs through SDL: on macOS each line starts with a date, time and process, and the compiler calls the
    // source "hlsl.hlsl". Keep the compiler's message, with the real path, so editors and terminals link to the file and line
    private static string CleanErrors(string errors, string rawPath)
    {
        var builder = new StringBuilder();
        foreach (var rawLine in errors.Split('\n'))
        {
            var line = LogPrefix().Replace(rawLine.TrimEnd('\r'), string.Empty);
            line = line.Replace("ERROR: ", string.Empty, StringComparison.Ordinal);
            var compilerMessage = line.IndexOf("hlsl.hlsl:", StringComparison.Ordinal);
            if (compilerMessage >= 0)
            {
                line = rawPath + line[(compilerMessage + "hlsl.hlsl".Length)..];
            }

            if (!string.IsNullOrWhiteSpace(line))
            {
                builder.Append("  ").AppendLine(line);
            }
        }

        return builder.ToString().TrimEnd();
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d+ \S+\[\d+:\d+\] ")]
    private static partial Regex LogPrefix();
}
