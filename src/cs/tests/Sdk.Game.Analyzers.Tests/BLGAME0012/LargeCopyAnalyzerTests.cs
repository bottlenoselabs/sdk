// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0012;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests.BLGAME0012;

public sealed class LargeCopyAnalyzerTests
{
    private const string Types = """
        using System.Runtime.InteropServices;
        using bottlenoselabs.Sdk.Game.Dna.Framework.Diagnostics;

        struct Big { public long A, B, C; }
        struct Small { public long A; }
        struct Pair { public long A, B; }
        struct Floats { public float A, B, C, D; }
        struct Doubles { public double A, B, C, D; }
        [AllowCopy] struct Allowed { public long A, B, C; }
        [StructLayout(LayoutKind.Explicit)] struct Union { [FieldOffset(0)] public long A; [FieldOffset(0)] public double B; }
        unsafe struct Buffer { public fixed byte Data[32]; }
        [System.Runtime.CompilerServices.InlineArray(4)] struct Longs { private long _element; }

        """;

    [Theory]
    [InlineData("static long M(in Big b) { ref readonly var c = ref b; return c.A; }")]
    [InlineData("static long M(in Big b) => b.A;")]
    [InlineData("static Big M() { var b = new Big(); b.A = 1; return default; }")]
    [InlineData("static void Take(in Big b) { } static void M(in Big b) => Take(b);")]
    [InlineData("static long M(System.Span<Big> s) { long n = 0; foreach (ref readonly var x in s) { n += x.A; } return n; }")]
    [InlineData("static Small M(in Small s) => s;")]
    [InlineData("static Allowed M(in Allowed a) => a;")]
    [InlineData("static Union M(in Union u) => u;")]
    public async Task CodeWithoutWarnings(string code)
    {
        Assert.Empty(await AnalyzerRunner.RunAsync(new LargeCopyAnalyzer(), Wrap(code)));
    }

    [Theory]
    [InlineData("static long M(in Big b) { var c = b; return c.A; }")]
    [InlineData("static long M(in Big b, ref Big c) { c = b; return c.A; }")]
    [InlineData("static void Take(Big b) { } static void M(in Big b) => Take(b);")]
    [InlineData("static Big M(in Big b) => b;")]
    [InlineData("static Big M() { var b = new Big(); return b; }")]
    [InlineData("static long M(System.Span<Big> s) { long n = 0; foreach (var x in s) { n += x.A; } return n; }")]
    [InlineData("static Buffer M(in Buffer b) => b;")]
    [InlineData("static Longs M(in Longs l) => l;")]
    public async Task CopiesOfALargeStructHaveAWarning(string code)
    {
        var diagnostic = Assert.Single(await AnalyzerRunner.RunAsync(new LargeCopyAnalyzer(), Wrap(code)));

        Assert.Equal("BLGAME0012", diagnostic.Id);
    }

    [Theory]
    [InlineData("Small", false)]
    [InlineData("Pair", false)]
    [InlineData("Floats", false)]
    [InlineData("Doubles", true)]
    [InlineData("Big", true)]
    [InlineData("System.Numerics.Vector3", false)]
    [InlineData("System.Numerics.Matrix4x4", true)]
    [InlineData("System.Runtime.Intrinsics.Vector128<float>", false)]
    [InlineData("System.Runtime.Intrinsics.Vector256<float>", true)]
    public async Task StructsOver16BytesAreLarge(
        string type,
        bool hasWarning)
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new LargeCopyAnalyzer(), Wrap($"static {type} M(in {type} value) => value;"));

        Assert.Equal(hasWarning ? 1 : 0, diagnostics.Length);
    }

    [Fact]
    public async Task TheAssemblyCanAllowCopiesOfATypeItDoesNotOwn()
    {
        const string code = """
            using bottlenoselabs.Sdk.Game.Dna.Framework.Diagnostics;

            [assembly: AllowCopy(typeof(System.Numerics.Matrix4x4))]

            static class C
            {
                static System.Numerics.Matrix4x4 M(in System.Numerics.Matrix4x4 m) => m;
            }
            """;

        Assert.Empty(await AnalyzerRunner.RunAsync(new LargeCopyAnalyzer(), code));
    }

    [Fact]
    public async Task TheMessageSaysWhy()
    {
        var diagnostic = Assert.Single(await AnalyzerRunner.RunAsync(new LargeCopyAnalyzer(), Wrap("static Big M(in Big b) => b;")));

        Assert.Equal(
            "This copies 'Big', which is 24 bytes, more than the 16 that fit in registers: use ref, in or ref readonly, or mark it [AllowCopy]",
            diagnostic.GetMessage(null));
    }

    [Fact]
    public async Task NothingWithoutTheProperty()
    {
        Assert.Empty(await AnalyzerRunner.RunAsync(new LargeCopyAnalyzer(), Wrap("static Big M(in Big b) => b;"), isEnabled: false));
    }

    private static string Wrap(string members)
    {
        return Types + "static class C { " + members + " }\n";
    }
}
