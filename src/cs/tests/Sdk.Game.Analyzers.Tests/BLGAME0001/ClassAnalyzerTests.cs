// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0001;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0001;

public sealed class ClassAnalyzerTests
{
    [Theory]
    [InlineData("class C { }", 1)]
    [InlineData("record R;", 1)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new ClassAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0001", x.Id));
    }

    [Fact]
    public async Task TheMessageSaysWhatToUseInstead()
    {
        var diagnostic = Assert.Single(await AnalyzerRunner.RunAsync(new ClassAnalyzer(), "class Player { }"));

        Assert.Equal("'Player' is a class, which the garbage collector keeps: make it a struct, a ref struct or a static class", diagnostic.GetMessage(null));
    }
}
