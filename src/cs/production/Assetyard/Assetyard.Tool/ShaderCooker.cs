// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using bottlenoselabs.SDL;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Cooks HLSL shaders: <c>&lt;name&gt;.hlsl</c>, with a function for each of its stages, to <c>&lt;name&gt;.shader</c>, a
///     <see cref="ShaderFile" /> with the code for Vulkan, Metal and Direct3D 12.
/// </summary>
internal static partial class ShaderCooker
{
    private const string ShaderExtension = ".hlsl";
    private const string IncludeExtension = ".hlsli";

    // SDL_shadercross's name for each stage, the extension of its extracted code, and the space that SDL has its uniform buffers in
    private static readonly (ShaderFileStage Stage, string Name, string Extension, uint UniformSpace)[] Stages =
    [
        (ShaderFileStage.Vertex, "vertex", ".vert", 1),
        (ShaderFileStage.Fragment, "fragment", ".frag", 3),
        (ShaderFileStage.Compute, "compute", ".comp", 2)
    ];

    private static readonly (ShaderFileFormat Format, string Name, string Extension)[] Formats =
    [
        (ShaderFileFormat.Spirv, "SPIRV", ".spv"),
        (ShaderFileFormat.Msl, "MSL", ".msl"),
        (ShaderFileFormat.Dxil, "DXIL", ".dxil")
    ];

    /// <summary>
    ///     Gets whether <paramref name="path" /> is a shader: an .hlsl file.
    /// </summary>
    public static bool IsShader(string path)
    {
        return !AssetProject.IsHidden(path) && path.EndsWith(ShaderExtension, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Gets whether <paramref name="path" /> is HLSL that shaders include, so it isn't cooked itself: an .hlsli file.
    /// </summary>
    public static bool IsInclude(string path)
    {
        return !AssetProject.IsHidden(path) && path.EndsWith(IncludeExtension, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Cooks a shader. On an error, logs it and leaves the shader's previous cooked file as it was.
    /// </summary>
    public static bool Cook(AssetProject project, string rawPath, ShaderCross shaderCross)
    {
        Log.Cooking(project, rawPath);
        var temporaryFolder = Directory.CreateTempSubdirectory("assetyard-");
        try
        {
            var source = Comments().Replace(File.ReadAllText(rawPath), " ");
            var entryPoints = EntryPoints().Matches(source).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            var stages = new List<ShaderFile.Stage>();
            foreach (var (stage, name, _, uniformSpace) in Stages)
            {
                var entryPoint = GetEntryPoint(stage);
                if (entryPoints.Contains(entryPoint))
                {
                    stages.Add(Compile(rawPath, stage, name, uniformSpace, entryPoint, shaderCross, temporaryFolder.FullName));
                }
            }

            if (stages.Count == 0)
            {
                throw new InvalidDataException(
                    $"  {rawPath}: it has no {GetEntryPoint(ShaderFileStage.Vertex)}, {GetEntryPoint(ShaderFileStage.Fragment)} or {GetEntryPoint(ShaderFileStage.Compute)} function. Name a file that shaders only include {IncludeExtension}.");
            }

            var cookedPath = CookedPath(project, rawPath);
            Directory.CreateDirectory(Path.GetDirectoryName(cookedPath)!);
            using (var stream = File.Create(cookedPath + Cooker.TemporaryExtension))
            {
                new ShaderFile(stages).Write(stream);
            }

            File.Move(cookedPath + Cooker.TemporaryExtension, cookedPath, overwrite: true);
            Log.Cooked(project, rawPath, project.Relative(cookedPath));
            return true;
        }
        catch (InvalidDataException exception)
        {
            Log.Failed(project, rawPath, exception.Message);
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Such as a file that an editor or the game still has open
            Log.Failed(project, rawPath, $"  {exception.Message}");
            return false;
        }
        finally
        {
            temporaryFolder.Delete(recursive: true);
        }
    }

    /// <summary>
    ///     Deletes a shader's cooked file, after its raw file was deleted or renamed.
    /// </summary>
    public static void DeleteCooked(AssetProject project, string rawPath)
    {
        var cookedPath = CookedPath(project, rawPath);
        if (File.Exists(cookedPath))
        {
            File.Delete(cookedPath);
            Log.Deleted(project, rawPath, "file was");
        }
    }

    /// <summary>
    ///     Writes the code in a cooked shader to a file for each stage and format, to look at it or give it to another tool.
    /// </summary>
    public static bool Extract(string cookedPath, string folder)
    {
        ShaderFile file;
        try
        {
            file = ShaderFile.Read(File.ReadAllBytes(cookedPath));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Error($"{cookedPath}: {exception.Message}");
            return false;
        }

        Directory.CreateDirectory(folder);
        foreach (var stage in file.Stages)
        {
            var name = Path.GetFileNameWithoutExtension(cookedPath) + Stages.First(item => item.Stage == stage.Kind).Extension;
            Log.Info($"{name}: {stage.Counts}, uniform buffers of {string.Join(", ", stage.UniformSizes.DefaultIfEmpty())} bytes");
            foreach (var code in stage.Codes)
            {
                var path = Path.Combine(folder, name + Formats.First(item => item.Format == code.Format).Extension);
                File.WriteAllBytes(path, code.Data.ToArray());
                Log.Info($"  {path}");
            }
        }

        return true;
    }

    // Throws InvalidDataException with the compiler's errors
    private static ShaderFile.Stage Compile(
        string rawPath,
        ShaderFileStage stage,
        string stageName,
        uint uniformSpace,
        string entryPoint,
        ShaderCross shaderCross,
        string temporaryFolder)
    {
        var codes = Formats
            .Select(format => new ShaderFile.Code(format.Format, Run(format.Name)))
            .ToList();
        var uniformSizes = SpirvUniforms.GetSizes(codes.First(code => code.Format == ShaderFileFormat.Spirv).Data.ToArray(), uniformSpace);
        using var json = JsonDocument.Parse(Run("JSON"));
        return new ShaderFile.Stage(stage, entryPoint, ReadCounts(json.RootElement, stage), uniformSizes, codes);

        byte[] Run(string format)
        {
            var output = Path.Combine(temporaryFolder, $"{stageName}.{format}");
            var (isSuccess, errors) = shaderCross.Run(
            [
                rawPath,
                "--source", "HLSL",
                "--dest", format,
                "--stage", stageName,
                "--entrypoint", entryPoint,
                // SDL_shadercross takes one include folder, and gives the compiler the source without its path: the shader's own
                // folder, so #include paths are relative to the shader, as in C
                "--include", Path.GetDirectoryName(rawPath)!,
                "--output", output
            ]);
            return isSuccess ? File.ReadAllBytes(output) : throw new InvalidDataException(CleanErrors(errors, rawPath));
        }
    }

    private static ShaderFileCounts ReadCounts(JsonElement json, ShaderFileStage stage)
    {
        var isCompute = stage == ShaderFileStage.Compute;
        return new ShaderFileCounts
        {
            Samplers = Get("samplers"),
            StorageTextures = Get(isCompute ? "readonly_storage_textures" : "storage_textures"),
            StorageBuffers = Get(isCompute ? "readonly_storage_buffers" : "storage_buffers"),
            WritableStorageTextures = isCompute ? Get("readwrite_storage_textures") : 0,
            WritableStorageBuffers = isCompute ? Get("readwrite_storage_buffers") : 0,
            UniformBuffers = Get("uniform_buffers"),
            ThreadsX = isCompute ? Get("threadcount_x") : 0,
            ThreadsY = isCompute ? Get("threadcount_y") : 0,
            ThreadsZ = isCompute ? Get("threadcount_z") : 0
        };

        uint Get(string name)
        {
            return json.GetProperty(name).GetUInt32();
        }
    }

    // VertexMain, FragmentMain or ComputeMain
    private static string GetEntryPoint(ShaderFileStage stage)
    {
        return $"{stage}Main";
    }

    // Assets/Cooked/Shaders/Sprite.shader for Assets/Raw/Shaders/Sprite.hlsl
    private static string CookedPath(AssetProject project, string rawPath)
    {
        return Path.ChangeExtension(project.GetCookedPath(rawPath), ShaderFile.Extension);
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

    [GeneratedRegex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"\b((?:Vertex|Fragment|Compute)Main)\s*\(")]
    private static partial Regex EntryPoints();
}
