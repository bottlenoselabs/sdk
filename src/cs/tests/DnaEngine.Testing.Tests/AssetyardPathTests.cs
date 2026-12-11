// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Reflection;
using System.Text.Json;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class AssetyardPathTests
{
    private const string PathSetting = "bottlenoselabs.DnaEngine.Editor.AssetyardPath";

    [Theory]
    [InlineData("Diorama", true)]
    [InlineData("Lava", true)]
    [InlineData("Outpost", true)]
    [InlineData("Paddles", false)]
    [InlineData("Fireworks", false)]
    public void InDebugTheEditorRunsThisRepositorysAssetyardForAGameWithAssets(string game, bool hasAssets)
    {
        var isDebug = typeof(AssetyardPathTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration == "Debug";
        var expected = isDebug && hasAssets ? Games.GetAssemblyPath("Assetyard") : null;

        Assert.Equal(expected, GetSetting(game));
        Assert.True(expected == null || File.Exists(expected));
    }

    private static string? GetSetting(string game)
    {
        var runtimeConfigPath = Path.ChangeExtension(Games.GetAssemblyPath(game), ".runtimeconfig.json");
        using var document = JsonDocument.Parse(File.ReadAllBytes(runtimeConfigPath));
        var options = document.RootElement.GetProperty("runtimeOptions");
        return options.TryGetProperty("configProperties", out var settings) && settings.TryGetProperty(PathSetting, out var path)
            ? path.GetString()
            : null;
    }
}
