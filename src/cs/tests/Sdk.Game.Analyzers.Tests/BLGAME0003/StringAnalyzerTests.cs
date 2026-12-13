// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0003;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0003;

public sealed class StringAnalyzerTests
{
    [Theory]
    [InlineData("static class C { static int M() { var s = \"a\"; return s.Length; } }", 2)]
    [InlineData("static class C { static int M(int a) => $\"{a}\".Length; }", 1)]
    [InlineData("static class C { static int M(int a) => nameof(a).Length; }", 1)]
    [InlineData("static class C { static int M(int a) => a.ToString().Length; }", 1)]
    [InlineData("struct S { public override string ToString() => nameof(S); }", 2)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new StringAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0003", x.Id));
    }
}
