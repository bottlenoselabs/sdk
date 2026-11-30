// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using System.Text.RegularExpressions;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Builds HLSL shaders: <c>&lt;name&gt;.&lt;stage&gt;.hlsl</c> to <c>.spv</c> (Vulkan), <c>.msl</c> (Metal), <c>.dxil</c>
///     (Direct3D 12), and <c>.json</c>, the resource counts SDL needs to create the shader.
/// </summary>
internal static partial class ShaderBuilder
{
    public const string SourceExtension = ".hlsl";
    public const string IncludeExtension = ".hlsli";

    // Written in this order: the .json last, so when it changes, the other three are already in place
    private static readonly (string Extension, string Format)[] Outputs =
        [(".spv", "SPIRV"), (".msl", "MSL"), (".dxil", "DXIL"), (".json", "JSON")];

    private const string TemporaryExtension = ".assetyard-tmp";

    /// <summary>
    ///     Gets whether <paramref name="path" /> is a shader Assetyard builds: an .hlsl file named after its stage.
    /// </summary>
    public static bool IsShader(string path)
    {
        return GetStage(path) != null;
    }

    /// <summary>
    ///     Gets whether <paramref name="path" /> is HLSL that a shader might include: an .hlsli file, or an .hlsl file not named
    ///     after a stage.
    /// </summary>
    public static bool IsInclude(string path)
    {
        return !IsHidden(path) &&
               (path.EndsWith(IncludeExtension, StringComparison.OrdinalIgnoreCase) ||
                (path.EndsWith(SourceExtension, StringComparison.OrdinalIgnoreCase) && !IsShader(path)));
    }

    // Editors and tools save through hidden temporary files, such as .Sprite.frag.hlsl.swp or .!31993!Sprite.frag.hlsl
    private static bool IsHidden(string path)
    {
        return Path.GetFileName(path).StartsWith('.', StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds a shader. On an error, logs it and leaves the shader's previous outputs as they were.
    /// </summary>
    public static bool Build(AssetProject project, string sourcePath, ShaderCross shaderCross)
    {
        var stage = GetStage(sourcePath)!;
        var outputBase = OutputBase(project, sourcePath);
        Directory.CreateDirectory(Path.GetDirectoryName(outputBase)!);

        foreach (var (extension, format) in Outputs)
        {
            string[] arguments =
            [
                sourcePath,
                "--source", "HLSL",
                "--dest", format,
                "--stage", stage,
                "--entrypoint", "main",
                // SDL_shadercross takes one include folder, and gives the compiler the source without its path: the shader's own
                // folder, so #include paths are relative to the shader, as in C
                "--include", Path.GetDirectoryName(sourcePath)!,
                "--output", outputBase + extension + TemporaryExtension
            ];
            var (isSuccess, errors) = shaderCross.Run(arguments);
            if (!isSuccess)
            {
                DeleteTemporaryFiles(outputBase);
                Log.Error($"{RelativeSource(project, sourcePath)}: failed\n{CleanErrors(errors, sourcePath)}");
                return false;
            }
        }

        foreach (var (extension, _) in Outputs)
        {
            File.Move(outputBase + extension + TemporaryExtension, outputBase + extension, overwrite: true);
        }

        Log.Info($"{RelativeSource(project, sourcePath)} -> {Path.GetRelativePath(project.OutputPath, outputBase)}.spv, .msl, .dxil, .json");
        return true;
    }

    /// <summary>
    ///     Deletes what a shader was built to, after its source was deleted or renamed.
    /// </summary>
    public static void DeleteOutputs(AssetProject project, string sourcePath)
    {
        var outputBase = OutputBase(project, sourcePath);
        var deletedCount = 0;
        foreach (var (extension, _) in Outputs)
        {
            if (File.Exists(outputBase + extension))
            {
                File.Delete(outputBase + extension);
                deletedCount++;
            }
        }

        if (deletedCount > 0)
        {
            Log.Info($"{RelativeSource(project, sourcePath)}: deleted, so its outputs were too");
        }
    }

    private static string? GetStage(string path)
    {
        if (!path.EndsWith(SourceExtension, StringComparison.OrdinalIgnoreCase) || IsHidden(path))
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

    // Assets/Shaders/Sprite.frag for AssetSources/Shaders/Sprite.frag.hlsl
    private static string OutputBase(AssetProject project, string sourcePath)
    {
        var output = project.GetOutputPath(sourcePath);
        return output[..^SourceExtension.Length];
    }

    private static string RelativeSource(AssetProject project, string sourcePath)
    {
        return Path.GetRelativePath(Path.GetDirectoryName(project.SourcesPath)!, sourcePath);
    }

    private static void DeleteTemporaryFiles(string outputBase)
    {
        foreach (var (extension, _) in Outputs)
        {
            File.Delete(outputBase + extension + TemporaryExtension);
        }
    }

    // SDL_shadercross logs through SDL: on macOS each line starts with a date, time and process, and the compiler calls the
    // source "hlsl.hlsl". Keep the compiler's message, with the real path, so editors and terminals link to the file and line
    private static string CleanErrors(string errors, string sourcePath)
    {
        var builder = new StringBuilder();
        foreach (var rawLine in errors.Split('\n'))
        {
            var line = LogPrefix().Replace(rawLine.TrimEnd('\r'), string.Empty);
            line = line.Replace("ERROR: ", string.Empty, StringComparison.Ordinal);
            var compilerMessage = line.IndexOf("hlsl.hlsl:", StringComparison.Ordinal);
            if (compilerMessage >= 0)
            {
                line = sourcePath + line[(compilerMessage + "hlsl.hlsl".Length)..];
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
