// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0005;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0005;

public sealed class CollectionAnalyzerTests
{
    [Theory]
    [InlineData("static class C { static System.Collections.Generic.List<int>? s_list; }", 1)]
    [InlineData("static class C { static System.Collections.Immutable.ImmutableArray<int> s_values; }", 1)]
    [InlineData("static class C { static System.Collections.Generic.IEnumerable<int> M() { yield return 1; } }", 1)]
    [InlineData("static class C { static int M() { return F().Current; static System.Collections.Generic.IEnumerator<int> F() { yield return 1; } } }", 1)]
    [InlineData("struct S { static bool M() { var b = new System.Text.StringBuilder(); return b.Length > 0; } }", 2)]
    public async Task FindsIt(
        string code,
        int count)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new CollectionAnalyzer(), code);

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, x => Assert.Equal("BLGAME0005", x.Id));
    }
}
