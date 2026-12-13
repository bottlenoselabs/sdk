// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0004;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0004;

public sealed class ArrayAnalyzerTests
{
    [Theory]
    [InlineData("static class C { static int[] M() => new int[1]; }", 2)]
    [InlineData("static class C { static int M(params int[] a) => a.Length; static int N() => M(1, 2); }", 2)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new ArrayAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0004", x.Id));
    }
}
