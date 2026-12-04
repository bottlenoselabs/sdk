// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender.Tests;

/// <summary>
///     Sets every setting of every generated modifier, and checks in Blender that each one arrives.
/// </summary>
public sealed class BlenderTests
{
    [Fact]
    public async Task EverySettingArrivesInBlender()
    {
        var blender = FindBlender();
        Assert.SkipWhen(blender == null, "No blender in PATH or ASSETYARD_BLENDER");

        var model = new Model();
        var target = model.AddMesh("Target", new Mesh());
        // Each modifier twice, so every switch is both on and off, and every enum has two of its values
        var types = typeof(Modifier).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(Modifier))).ToList();
        var modifiers = types.SelectMany(type => new[] { Create(type, target, isFirst: true), Create(type, target, isFirst: false) }).ToList();
        var settingCount = modifiers.Sum(modifier => modifier.GetType().GetProperties().Length);

        var path = Path.GetTempFileName();
        try
        {
            await using (var stream = File.Create(path))
            await using (var json = new Utf8JsonWriter(stream))
            {
                json.WriteStartArray();
                modifiers.ForEach(modifier => modifier.Write(json, model));
                json.WriteEndArray();
            }

            var output = await RunAsync(blender, path);
            var problems = output.Split('\n').Where(line => line.StartsWith("PROBLEM ", StringComparison.Ordinal)).ToList();
            Assert.True(problems.Count == 0, string.Join('\n', problems));
            Assert.Contains($"CHECKED {settingCount}\n", output.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static Modifier Create(
        Type type,
        ModelObject target,
        bool isFirst)
    {
        var modifier = (Modifier)Activator.CreateInstance(type)!;
        foreach (var property in type.GetProperties())
        {
            property.SetValue(modifier, CreateValue(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType, target, isFirst));
        }

        return modifier;
    }

    private static object CreateValue(
        Type type,
        ModelObject target,
        bool isFirst)
    {
        if (type.IsEnum)
        {
            var values = Enum.GetValuesAsUnderlyingType(type);
            // Not None, the first value of an enum with flags
            var first = type.IsDefined(typeof(FlagsAttribute)) ? 1 : 0;
            return Enum.ToObject(type, values.GetValue(isFirst ? first : values.Length - 1)!);
        }

        return type switch
        {
            _ when type == typeof(bool) => isFirst,
            _ when type == typeof(int) => isFirst ? 2 : 3,
            _ when type == typeof(float) => isFirst ? 0.25f : 0.75f,
            _ when type == typeof(string) => isFirst ? "First" : "Second",
            _ when type == typeof(Vector2) => isFirst ? new Vector2(0.25f, 0.5f) : new Vector2(0.5f, 0.75f),
            _ when type == typeof(Vector3) => isFirst ? new Vector3(0.25f, 0.5f, 0.75f) : new Vector3(1, 2, 3),
            _ when type == typeof(ModelObject) => target,
            _ => throw new NotSupportedException($"No test value for {type}")
        };
    }

    private static string? FindBlender()
    {
        var configured = Environment.GetEnvironmentVariable("ASSETYARD_BLENDER");
        if (!string.IsNullOrEmpty(configured))
        {
            return configured;
        }

        var fileName = OperatingSystem.IsWindows() ? "blender.exe" : "blender";
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Select(folder => Path.Combine(folder, fileName))
            .FirstOrDefault(File.Exists);
    }

    private static async Task<string> RunAsync(string blender, string path)
    {
        var script = Path.Combine(AppContext.BaseDirectory, "Blender", "check_modifiers.py");
        var startInfo = new ProcessStartInfo(blender, ["--background", "--factory-startup", "--python-exit-code", "1", "--python", script, "--", path])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = Process.Start(startInfo)!;
        var errorsTask = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var errors = await errorsTask;
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, errors);
        return output;
    }
}
