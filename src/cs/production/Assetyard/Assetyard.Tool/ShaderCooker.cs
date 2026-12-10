// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard;

internal static partial class ShaderCooker
{
    private const string ShaderExtension = ".hlsl";
    private const string IncludeExtension = ".hlsli";
    private const string CSharpExtension = ".shader.cs";

    private const uint ReadOnlySpace = 0;
    private const uint WritableSpace = 1;

    private static readonly ConcurrentDictionary<string, Dictionary<string, DateTime>> CSharpIncludes = new(StringComparer.OrdinalIgnoreCase);

    private static readonly (ShaderFileStage Stage, string Name, string Extension, uint TextureSpace, uint UniformSpace)[] Stages =
    [
        (ShaderFileStage.Vertex, "vertex", ".vert", 0, 1),
        (ShaderFileStage.Fragment, "fragment", ".frag", 2, 3),
        (ShaderFileStage.Compute, "compute", ".comp", 0, 2)
    ];

    private static readonly (ShaderFileFormat Format, string Name, string Extension)[] Formats =
    [
        (ShaderFileFormat.Spirv, "SPIRV", ".spv"),
        (ShaderFileFormat.Msl, "MSL", ".msl"),
        (ShaderFileFormat.Dxil, "DXIL", ".dxil")
    ];

    public static bool IsShader(string path)
    {
        return !AssetProject.IsHidden(path) &&
               (path.EndsWith(ShaderExtension, StringComparison.OrdinalIgnoreCase) || IsCSharp(path));
    }

    public static bool IsCSharp(string path)
    {
        return path.EndsWith(CSharpExtension, StringComparison.OrdinalIgnoreCase);
    }

    public static List<string> GetShadersWithChangedIncludes()
    {
        return CSharpIncludes
            .Where(shader => File.Exists(shader.Key) && shader.Value.Any(include => File.GetLastWriteTimeUtc(include.Key) != include.Value))
            .Select(shader => shader.Key)
            .ToList();
    }

    public static bool IsInclude(string path)
    {
        return !AssetProject.IsHidden(path) && path.EndsWith(IncludeExtension, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Cook(
        AssetProject project,
        string rawPath,
        ShaderCross shaderCross)
    {
        Log.Cooking(project, rawPath);
        var rawBase = RemoveExtension(rawPath);
        var other = new[] { ShaderExtension, CSharpExtension, ShaderFile.Extension }
            .Select(extension => rawBase + extension)
            .FirstOrDefault(path => !path.Equals(rawPath, StringComparison.OrdinalIgnoreCase) && File.Exists(path));
        if (other != null)
        {
            Log.Failed(project, rawPath, $"  {project.Relative(other)} cooks to the same file; rename one of them");
            return false;
        }

        var temporaryFolder = Directory.CreateTempSubdirectory("assetyard-");
        try
        {
            var hlslPath = rawPath;
            string? warnings = null;
            if (IsCSharp(rawPath))
            {
                hlslPath = Path.Combine(temporaryFolder.FullName, "shader" + ShaderExtension);
                (var hlsl, warnings) = Translate(rawPath);
                File.WriteAllText(hlslPath, hlsl);
            }

            var source = Comments().Replace(File.ReadAllText(hlslPath), " ");
            var entryPoints = EntryPoints().Matches(source).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            var stages = new List<ShaderFile.Stage>();
            foreach (var (stage, name, _, textureSpace, uniformSpace) in Stages)
            {
                var entryPoint = GetEntryPoint(stage);
                if (entryPoints.Contains(entryPoint))
                {
                    stages.Add(Compile(rawPath, hlslPath, stage, name, textureSpace, uniformSpace, entryPoint, shaderCross, temporaryFolder.FullName));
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
            Log.Cooked(project, rawPath, project.Relative(cookedPath), warnings);
            return true;
        }
        catch (InvalidDataException exception)
        {
            Log.Failed(project, rawPath, exception.Message);
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Failed(project, rawPath, $"  {exception.Message}");
            return false;
        }
        finally
        {
            temporaryFolder.Delete(recursive: true);
        }
    }

    public static void DeleteCooked(AssetProject project, string rawPath)
    {
        var cookedPath = CookedPath(project, rawPath);
        if (File.Exists(cookedPath))
        {
            File.Delete(cookedPath);
            Log.Deleted(project, rawPath, "file was");
        }
    }

    public static bool Extract(string cookedPath, string folder)
    {
        if (IsCSharp(cookedPath))
        {
            return ExtractHlsl(Path.GetFullPath(cookedPath), folder);
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(cookedPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Error($"{cookedPath}: {exception.Message}");
            return false;
        }

        if (!ShaderFile.TryRead(bytes, out var file, out var error))
        {
            Log.Error($"{cookedPath}: {error}");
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

    private static bool ExtractHlsl(string path, string folder)
    {
        string hlsl;
        try
        {
            (hlsl, _) = Translate(path);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Error(exception.Message);
            return false;
        }

        Directory.CreateDirectory(folder);
        var hlslPath = Path.Combine(folder, Path.GetFileName(RemoveExtension(path)) + ShaderExtension);
        File.WriteAllText(hlslPath, LineDirectives().Replace(hlsl, string.Empty));
        Log.Info(hlslPath);
        return true;
    }

    private static (string Hlsl, string? Warnings) Translate(string path)
    {
        var includes = ShaderSource.GetIncludes(path);
        CSharpIncludes[path] = includes.ToDictionary(include => include, File.GetLastWriteTimeUtc, StringComparer.OrdinalIgnoreCase);
        return ShaderSource.Translate(path);
    }

    private static ShaderFile.Stage Compile(
        string rawPath,
        string hlslPath,
        ShaderFileStage stage,
        string stageName,
        uint textureSpace,
        uint uniformSpace,
        string entryPoint,
        ShaderCross shaderCross,
        string temporaryFolder)
    {
        var codes = Formats
            .Select(format => new ShaderFile.Code(format.Format, Run(format.Name)))
            .ToList();
        var spirv = codes.First(code => code.Format == ShaderFileFormat.Spirv).Data.ToArray();
        var resources = new SpirvResources(spirv, onlyUsed: stage == ShaderFileStage.Compute);
        var uniformSizes = resources.GetUniformSizes(uniformSpace);
        using var json = JsonDocument.Parse(Run("JSON"));
        var counts = ReadCounts(json.RootElement, stage);
        var samplerCount = Math.Max(counts.Samplers, resources.GetSamplerSlotCount(textureSpace));
        var textureCount = Math.Max(samplerCount + counts.StorageTextures, resources.GetTextureRegisterCount(textureSpace));
        var registerCount = resources.GetStorageBufferRegisterCount(textureSpace);
        var slotCounts = counts with
        {
            Samplers = samplerCount,
            StorageTextures = textureCount - samplerCount,
            StorageBuffers = registerCount > textureCount ? Math.Max(counts.StorageBuffers, registerCount - textureCount) : counts.StorageBuffers,
            UniformBuffers = Math.Max(counts.UniformBuffers, (uint)uniformSizes.Length)
        };
        if (stage == ShaderFileStage.Compute)
        {
            ThrowOnUnusedSlots(rawPath, counts, slotCounts, resources);
            var writableRegisterCount = resources.GetStorageBufferRegisterCount(WritableSpace);
            if (writableRegisterCount > counts.WritableStorageTextures)
            {
                slotCounts = slotCounts with { WritableStorageBuffers = writableRegisterCount - counts.WritableStorageTextures };
            }
        }

        return new ShaderFile.Stage(stage, entryPoint, slotCounts, uniformSizes, codes);

        byte[] Run(string format)
        {
            var output = Path.Combine(temporaryFolder, $"{stageName}.{format}");
            var (isSuccess, errors) = shaderCross.Run(
            [
                hlslPath,
                "--source", "HLSL",
                "--dest", format,
                "--stage", stageName,
                "--entrypoint", entryPoint,
                "--include", Path.GetDirectoryName(rawPath)!,
                "--output", output
            ]);
            return isSuccess ? File.ReadAllBytes(output) : throw new InvalidDataException(CleanErrors(errors, rawPath));
        }
    }

    private static void ThrowOnUnusedSlots(
        string rawPath,
        ShaderFileCounts used,
        ShaderFileCounts slots,
        SpirvResources resources)
    {
        string? kind = null;
        if (used.UniformBuffers != slots.UniformBuffers)
        {
            kind = "uniform buffer";
        }
        else if (used.Samplers + used.StorageTextures != resources.GetTextureRegisterCount(ReadOnlySpace) ||
                 used.WritableStorageTextures != resources.GetTextureRegisterCount(WritableSpace))
        {
            kind = "texture";
        }
        else if (used.StorageBuffers != slots.StorageBuffers)
        {
            kind = "storage buffer";
        }

        if (kind != null)
        {
            throw new InvalidDataException($"  {rawPath}: error: ComputeMain doesn't use a {kind} that comes before one that it uses, which Metal can't have: remove it, or put it last");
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

    private static string GetEntryPoint(ShaderFileStage stage)
    {
        return $"{stage}Main";
    }

    private static string CookedPath(AssetProject project, string rawPath)
    {
        return RemoveExtension(project.GetCookedPath(rawPath)) + ShaderFile.Extension;
    }

    private static string RemoveExtension(string path)
    {
        return path[..^(IsCSharp(path) ? CSharpExtension : ShaderExtension).Length];
    }

    private static string CleanErrors(string errors, string rawPath)
    {
        if (Path.DirectorySeparatorChar != '/' && IsCSharp(rawPath))
        {
            errors = errors.Replace(rawPath.Replace('\\', '/'), rawPath, StringComparison.OrdinalIgnoreCase);
        }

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

    [GeneratedRegex("^#line .*\n", RegexOptions.Multiline)]
    private static partial Regex LineDirectives();
}
