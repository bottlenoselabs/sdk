// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0007;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0007;

public sealed class DelegateAnalyzerTests
{
    [Theory]
    [InlineData("static class C { static System.Func<int>? s_f; }", 1)]
    [InlineData("delegate void D();", 1)]
    [InlineData("static class C { static void M() { System.Action a = static () => { }; a(); } }", 2)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new DelegateAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0007", x.Id));
    }
}
