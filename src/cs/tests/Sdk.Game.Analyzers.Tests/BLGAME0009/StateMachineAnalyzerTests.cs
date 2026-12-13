// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0009;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0009;

public sealed class StateMachineAnalyzerTests
{
    [Theory]
    [InlineData("static class C { static async System.Threading.Tasks.Task M() { await System.Threading.Tasks.Task.Yield(); } }", 3)]
    [InlineData("static class C { static System.Collections.Generic.IEnumerable<int> M() { yield return 1; } }", 1)]
    [InlineData("static class C { static int M() { return F().Current; static System.Collections.Generic.IEnumerator<int> F() { yield return 1; } } }", 1)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new StateMachineAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0009", x.Id));
    }
}
