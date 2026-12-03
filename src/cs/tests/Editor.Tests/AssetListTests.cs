// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.GameEngine.Editor.Tests;

public sealed class AssetListTests
{
    private readonly AssetList _assets = new();

    [Fact]
    public void AnAssetGoesFromCookingToFailedToCooked()
    {
        Apply("cooking", "Raw/A.frag.hlsl");
        Assert.Equal(1, _assets.CookingCount);

        _assets.Apply(new AssetyardEvent("failed", "/game/Assets/Raw/A.frag.hlsl", "Raw/A.frag.hlsl", "  /game/Assets/Raw/A.frag.hlsl:3:12: error", true));
        var failed = Assert.Single(_assets.Assets);
        Assert.Equal((AssetStatus.Failed, "  A.frag.hlsl:3:12: error"), (failed.Status, failed.Error));
        Assert.Equal((0, 1), (_assets.CookingCount, _assets.FailedCount));

        Apply("cooked", "Raw/A.frag.hlsl");
        var cooked = Assert.Single(_assets.Assets);
        Assert.Equal((AssetStatus.Cooked, null), (cooked.Status, cooked.Error));
        Assert.Equal(0, _assets.FailedCount);
    }

    [Fact]
    public void DeletingAFolderRemovesWhatIsInIt()
    {
        Apply("cooked", "Raw/Models/A.blend");
        Apply("unchanged", "Raw/Models/B.blend");
        Apply("cooked", "Raw/Models.txt");

        Apply("deleted", "Raw/Models");

        Assert.Equal("Raw/Models.txt", Assert.Single(_assets.Assets).Name);
    }

    [Fact]
    public void OnlyErrorsThatAreNotAboutAnAssetAreKept()
    {
        _assets.Apply(new AssetyardEvent("message", Message: "Watching /game"));
        _assets.Apply(new AssetyardEvent("message", Message: "Cooked 3 asset(s); 1 failed.", IsError: true));
        _assets.Apply(new AssetyardEvent("message", Message: "Blender not found", IsError: true));

        Assert.Equal(["Blender not found"], _assets.Errors);
    }

    [Fact]
    public void EventsOfANewerAssetyardAreIgnored()
    {
        Apply("photographed", "Raw/A.blend");

        Assert.Empty(_assets.Assets);
    }

    private void Apply(string type, string name)
    {
        _assets.Apply(new AssetyardEvent(type, "/game/Assets/" + name, name));
    }
}
