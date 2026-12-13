// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0008;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0008;

public sealed class BoxingAnalyzerTests
{
    [Theory]
    [InlineData("static class C { static bool M(int a) { System.IComparable c = a; return c != null; } }", 1)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new BoxingAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0008", x.Id));
    }
}
