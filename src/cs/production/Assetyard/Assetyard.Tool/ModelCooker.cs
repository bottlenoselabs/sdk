// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Text.Json;

namespace bottlenoselabs.Assetyard;

internal static class ModelCooker
{
    private const string BlendExtension = ".blend";
    private const string ScriptExtension = ".model.cs";
    private const string CodeExtension = ".cs";
    private const string CookedExtension = ".glb";

    private const string ErrorPrefix = "ASSETYARD: ";

    private static readonly Lock ScriptLock = new();

    private static readonly ConcurrentDictionary<string, HashSet<string>> ScriptTextures = new(StringComparer.OrdinalIgnoreCase);

    private static readonly SemaphoreSlim BlenderSlots = new(Math.Clamp(Environment.ProcessorCount / 2, 1, 4));

    public static bool IsModel(string path)
    {
        return !AssetProject.IsHidden(path) && (HasExtension(path, BlendExtension) || IsScript(path));
    }

    public static bool IsScript(string path)
    {
        return !AssetProject.IsHidden(path) && HasExtension(path, ScriptExtension);
    }

    public static bool IsInclude(string path)
    {
        return !AssetProject.IsHidden(path) && HasExtension(path, CodeExtension) && !IsScript(path) && !ShaderCooker.IsCSharp(path);
    }

    public static bool IsLeftover(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Length > BlendExtension.Length &&
               extension.StartsWith(BlendExtension, StringComparison.OrdinalIgnoreCase) &&
               extension[BlendExtension.Length..].All(character => char.IsAsciiDigit(character) || character == '@');
    }

    public static bool? Cook(AssetProject project, string rawPath)
    {
        Log.Cooking(project, rawPath);
        var rawBase = RemoveExtension(rawPath);
        var other = new[] { BlendExtension, ScriptExtension, CookedExtension }
            .Select(extension => rawBase + extension)
            .FirstOrDefault(path => !path.Equals(rawPath, StringComparison.OrdinalIgnoreCase) && File.Exists(path));
        if (other != null)
        {
            Log.Failed(project, rawPath, $"  {project.Relative(other)} cooks to the same file; rename one of them");
            return false;
        }

        var blender = Blender.Path;
        if (blender == null)
        {
            Log.Failed(project, rawPath, "  Cooking a model needs Blender");
            return false;
        }

        var temporaryFolder = Directory.CreateTempSubdirectory("assetyard-");
        try
        {
            var sourcePath = rawPath;
            if (IsScript(rawPath))
            {
                sourcePath = Path.Combine(temporaryFolder.FullName, "model.json");
                if (!RunScript(project, rawPath, sourcePath))
                {
                    return false;
                }
            }

            var glbPath = Path.Combine(temporaryFolder.FullName, "model" + CookedExtension);
            string[] arguments =
            [
                "--background",
                "--factory-startup",
                "--disable-autoexec",
                "--python-exit-code", "1",
                "--python", Path.Combine(AppContext.BaseDirectory, "Blender", "cook_model.py"),
                "--", sourcePath, glbPath, Path.GetDirectoryName(rawPath)!
            ];

            BlenderSlots.Wait();
            bool isSuccess;
            string errors;
            try
            {
                (isSuccess, _, errors) = Tool.Run(blender, arguments);
            }
            finally
            {
                BlenderSlots.Release();
            }

            if (!isSuccess || !File.Exists(glbPath))
            {
                Log.Failed(project, rawPath, CleanErrors(errors));
                return false;
            }

            var warnings = new List<string>();
            var glb = ModelTextures.Compress(File.ReadAllBytes(glbPath), warnings, out var error);
            glb = glb == null ? null : ModelMeshes.Optimize(glb, warnings, out error);
            if (glb == null)
            {
                Log.Failed(project, rawPath, error!);
                return false;
            }

            return Write(project, rawPath, glb, warnings.Count > 0 ? string.Join(Environment.NewLine, warnings) : null);
        }
        finally
        {
            temporaryFolder.Delete(recursive: true);
        }
    }

    public static List<string> GetScriptsWithTexture(string path)
    {
        return ScriptTextures.Where(item => item.Value.Contains(path) && File.Exists(item.Key)).Select(item => item.Key).ToList();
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

    private static bool RunScript(
        AssetProject project,
        string rawPath,
        string jsonPath)
    {
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        string[] arguments = ["run", "--file", rawPath, "--property:PublishAot=false"];
        var environment = new Dictionary<string, string> { ["ASSETYARD_MODEL_OUTPUT"] = jsonPath };
        bool isSuccess;
        string output;
        string errors;
        lock (ScriptLock)
        {
            (isSuccess, output, errors) = Tool.Run(string.IsNullOrEmpty(dotnet) ? "dotnet" : dotnet, arguments, Path.GetDirectoryName(rawPath), environment);
        }

        if (!isSuccess)
        {
            var lines = SplitLines(output).Concat(SplitLines(errors)).ToList();
            var compilerErrors = lines.Where(line => line.Contains(": error ", StringComparison.Ordinal)).Distinct().ToList();
            Log.Failed(project, rawPath, Indent(compilerErrors.Count > 0 ? compilerErrors : lines));
            return false;
        }

        if (!string.IsNullOrWhiteSpace(output))
        {
            Log.Info($"{project.Relative(rawPath)}:\n{Indent(SplitLines(output))}");
        }

        if (!File.Exists(jsonPath))
        {
            Log.Failed(project, rawPath, "  The script didn't save a model; end it with model.Save()");
            return false;
        }

        ScriptTextures[rawPath] = ReadTextures(jsonPath, Path.GetDirectoryName(rawPath)!);
        return true;
    }

    private static HashSet<string> ReadTextures(string jsonPath, string folder)
    {
        var textures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(File.ReadAllBytes(jsonPath));
        foreach (var material in document.RootElement.GetProperty("materials").EnumerateArray())
        {
            foreach (var property in material.EnumerateObject())
            {
                if ((property.Name == "texture" || property.Name.EndsWith("_texture", StringComparison.Ordinal)) && property.Value.GetString() is { } path)
                {
                    textures.Add(Path.GetFullPath(path, folder));
                }
            }
        }

        return textures;
    }

    private static bool? Write(
        AssetProject project,
        string rawPath,
        byte[] glb,
        string? warnings)
    {
        var cookedPath = CookedPath(project, rawPath);
        if (File.Exists(cookedPath) && File.ReadAllBytes(cookedPath).AsSpan().SequenceEqual(glb))
        {
            Log.Unchanged(project, rawPath);
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(cookedPath)!);
        var temporaryPath = cookedPath + Cooker.TemporaryExtension;
        File.WriteAllBytes(temporaryPath, glb);
        File.Move(temporaryPath, cookedPath, overwrite: true);
        Log.Cooked(project, rawPath, project.Relative(cookedPath), warnings);
        return true;
    }

    private static string CookedPath(AssetProject project, string rawPath)
    {
        return RemoveExtension(project.GetCookedPath(rawPath)) + CookedExtension;
    }

    private static string RemoveExtension(string path)
    {
        return path[..^(IsScript(path) ? ScriptExtension : BlendExtension).Length];
    }

    private static bool HasExtension(string path, string extension)
    {
        return path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
    }

    private static string CleanErrors(string errors)
    {
        var lines = SplitLines(errors);
        var ours = lines
            .Where(line => line.StartsWith(ErrorPrefix, StringComparison.Ordinal))
            .Select(line => line[ErrorPrefix.Length..])
            .ToList();
        return lines.Count == 0 ? "  Blender stopped without an error message" : Indent(ours.Count > 0 ? ours : lines);
    }

    private static List<string> SplitLines(string text)
    {
        return text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
    }

    private static string Indent(IEnumerable<string> lines)
    {
        return string.Join(Environment.NewLine, lines.Select(line => "  " + line));
    }
}
