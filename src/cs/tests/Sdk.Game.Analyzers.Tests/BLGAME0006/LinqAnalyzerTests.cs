// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0006;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0006;

public sealed class LinqAnalyzerTests
{
    [Theory]
    [InlineData("using System.Linq; static class C { static bool M(int a) => Enumerable.Range(0, a).Any(); }", 2)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new LinqAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0006", x.Id));
    }
}
