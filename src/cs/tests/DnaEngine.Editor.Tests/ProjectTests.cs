// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Editor.Tests;

public sealed class ProjectTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("game-editor-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void AProjectHasRawAssetsNextToTheCookedOnes()
    {
        var cooked = Path.Combine(_folder, "Assets", "Cooked");
        Directory.CreateDirectory(cooked);
        Assert.Null(GameEditor.GetProjectFolder(cooked));

        Directory.CreateDirectory(Path.Combine(_folder, "Assets", "Raw"));
        Assert.Equal(_folder, GameEditor.GetProjectFolder(cooked));
        Assert.Equal(_folder, GameEditor.GetProjectFolder(cooked + Path.DirectorySeparatorChar));
        Assert.Null(GameEditor.GetProjectFolder(Path.Combine(_folder, "Assets")));
    }

    [Theory]
    [InlineData("{\"tools\": {\"bottlenoselabs.assetyard\": {\"version\": \"1.0.0\"}}}", "dotnet assetyard")]
    [InlineData("{\"tools\": {\"other\": {}}}", "assetyard")]
    [InlineData("{}", "assetyard")]
    [InlineData("not JSON", "assetyard")]
    public void TheRepositorysAssetyardIsUsedIfItPinsOne(string manifest, string command)
    {
        var project = Path.Combine(_folder, "src", "Game");
        Directory.CreateDirectory(project);
        Directory.CreateDirectory(Path.Combine(_folder, ".config"));
        File.WriteAllText(Path.Combine(_folder, ".config", "dotnet-tools.json"), manifest);

        Assert.Equal(command, string.Join(' ', AssetyardCommand.Find(project)));
    }

    [Fact]
    public void AnAssetyardThatTheBuildSetsComesFirst()
    {
        var project = Path.Combine(_folder, "src", "Game");
        Directory.CreateDirectory(project);
        Directory.CreateDirectory(Path.Combine(_folder, ".config"));
        File.WriteAllText(Path.Combine(_folder, ".config", "dotnet-tools.json"), "{\"tools\": {\"bottlenoselabs.assetyard\": {}}}");
        var assetyardPath = Path.Combine(_folder, "Assetyard.dll");

        Assert.Equal(["dotnet", assetyardPath], AssetyardCommand.Find(project, assetyardPath));
        Assert.Equal(["dotnet", "assetyard"], AssetyardCommand.Find(project, null));
    }

    [Fact]
    public void ModelsAreFoundByThePathTheyAreLoadedWith()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "Models", "Props"));
        File.WriteAllText(Path.Combine(_folder, "Models", "Tree.glb"), string.Empty);
        File.WriteAllText(Path.Combine(_folder, "Models", "Props", "Crate.glb"), string.Empty);
        File.WriteAllText(Path.Combine(_folder, "Models", "Notes.txt"), string.Empty);

        Assert.Equal(["Models/Props/Crate.glb", "Models/Tree.glb"], ModelsPanel.FindModels(_folder));
        Assert.Empty(ModelsPanel.FindModels(Path.Combine(_folder, "Missing")));
    }

    [Fact]
    public void ACommandThatDoesNotExistSaysSo()
    {
        Assert.Null(AssetyardProcess.Start(["no-such-assetyard"], _folder, out var error));
        Assert.Contains("no-such-assetyard", error, StringComparison.Ordinal);
    }
}
