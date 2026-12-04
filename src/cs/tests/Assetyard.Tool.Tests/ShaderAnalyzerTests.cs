// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using bottlenoselabs.Assetyard.Shaders.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     What Assetyard says about shaders in C#, with the analyzer that editors use too.
/// </summary>
public sealed class ShaderAnalyzerTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("assetyard-tests-");

    public ShaderAnalyzerTests()
    {
        WriteEditorConfig(string.Empty);
    }

    public void Dispose()
    {
        _folder.Delete(recursive: true);
    }

    [Theory]
    [InlineData("var a = x + 1; return a * 2;")]
    // 3
    [InlineData("return Sin((x * 2) + 1);")]
    // Constants aren't calculations, also as vectors
    [InlineData("var a = new Vector2(1, 2) + (x * new Vector2(3, -4)); return a.X;")]
    [InlineData("return x < 1 ? x : -1;")]
    // A step for each field
    [InlineData("var p = new Pair { A = Sin((x * 2) + 1), B = Cos((x * 2) + 1) }; return p.A;")]
    [InlineData("for (var i = 0; i < 3; i++) { x += i * 2; } return x;")]
    public void ReadableCodeHasNoWarnings(string code)
    {
        Assert.Null(GetWarnings(code));
    }

    [Theory]
    [InlineData("return 1 + (2 * Sin((x * 3) + x));", "BLSHADER0101: This does 5 calculations, and 3 is the most that's easy to read")]
    [InlineData("x += 1 + (2 * Sin((x * 3) + x)); return x;", "BLSHADER0101: This does 5 calculations")]
    [InlineData("if (x > 1 && x < 2 && x != 1.5f) { return 1; } return x;", "BLSHADER0101: This does 5 calculations")]
    [InlineData("while (Sin((x * 3) + x) < 0) { x++; } return x;", "BLSHADER0101: This does 4 calculations")]
    [InlineData("var p = new Pair { A = 1 + (2 * Sin((x * 3) + x)) }; return p.A;", "BLSHADER0101: This does 5 calculations")]
    [InlineData("return x < 1 ? x * 2 : x;", "BLSHADER0102")]
    [InlineData("return x < 1 ? x : Sin(x);", "BLSHADER0102")]
    public void HardToReadCodeHasAWarning(string code, string expected)
    {
        var warnings = GetWarnings(code);
        Assert.NotNull(warnings);
        Assert.Contains(expected, warnings, StringComparison.Ordinal);
        Assert.Matches(@"Test\.shader\.cs:8:\d+: warning: BLSHADER", warnings);
        Assert.DoesNotContain('\n', warnings);
    }

    [Fact]
    public void AMainFunctionThatIsNotPublicHasAWarning()
    {
        var warnings = Translate("public sealed class Test : Shader { private Vector4 FragmentMain() => default; }").Warnings;
        Assert.Contains("warning: BLSHADER0103: FragmentMain isn't public", warnings, StringComparison.Ordinal);
    }

    [Fact]
    public void IncludedFunctionsAreCheckedWhenTheShaderUsesThem()
    {
        File.WriteAllText(
            Path.Combine(_folder.FullName, "Other.cs"),
            "public static class Other\n{\n    public static float Used(float x) => x * x * x * x * x;\n    public static float Unused(float x) => x * x * x * x * x;\n}");
        var warnings = Translate(
            "public sealed class Test : Shader { public Vector4 FragmentMain() => new(Other.Used(1)); }",
            "#:include Other.cs").Warnings;
        Assert.Contains("Other.cs:3:", warnings, StringComparison.Ordinal);
        Assert.DoesNotContain("Other.cs:4:", warnings, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCodeStyleOfTheSdksIsCheckedToo()
    {
        const string code = "public sealed class Test : Shader { public Vector4 FragmentMain() => new(Add(1, 2, 3)); private static float Add(float a, float b, float c) => a + b + c; }";
        Assert.Contains("warning: BLSTYLE0001: 'Add' has 3 parameters", Translate(code).Warnings, StringComparison.Ordinal);
        Assert.Contains("warning: BLSTYLE0101: <summary> has no text", Translate("/// <summary></summary>\npublic sealed class Test : Shader { public Vector4 FragmentMain() => default; }").Warnings, StringComparison.Ordinal);

        WriteEditorConfig("csharp_max_formal_parameters_on_line = 3");
        Assert.Null(Translate(code).Warnings);
    }

    [Fact]
    public void EditorConfigChangesTheWarnings()
    {
        const string code = "return 1 + (2 * Sin((x * 3) + x));";
        WriteEditorConfig("assetyard_shader_max_calculations = 5");
        Assert.Null(GetWarnings(code));

        WriteEditorConfig("dotnet_diagnostic.BLSHADER0101.severity = none");
        Assert.Null(GetWarnings(code));

        WriteEditorConfig("dotnet_diagnostic.BLSHADER0101.severity = error");
        var exception = Assert.Throws<InvalidDataException>(() => GetWarnings(code));
        Assert.Contains("error: BLSHADER0101", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APragmaTurnsAWarningOff()
    {
        Assert.Null(GetWarnings("\n#pragma warning disable BLSHADER0102\nreturn x < 1 ? x * 2 : x;\n"));
    }

    [Fact]
    public void ErrorsCannotBeTurnedOff()
    {
        WriteEditorConfig("dotnet_diagnostic.BLSHADER0002.severity = none");
        var exception = Assert.Throws<InvalidDataException>(() => Translate("#pragma warning disable BLSHADER0002\npublic sealed class Test : Shader;"));
        Assert.Contains("error: BLSHADER0002: Test has no VertexMain, FragmentMain or ComputeMain", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("BLSHADER0001", "public sealed class Test;")]
    [InlineData("BLSHADER0001", "public sealed class A : Shader; public sealed class B : Shader;")]
    [InlineData("BLSHADER0002", "public sealed class Test : Shader;")]
    [InlineData("BLSHADER0003", "public sealed class Test : Shader { public Vector4 FragmentMain() => default; public Vector4 FragmentMain(float x) => default; }")]
    [InlineData("BLSHADER0004", "public sealed class Test : Shader { public Vector4 VertexMain([VertexId] int id) => default; }")]
    [InlineData("BLSHADER0004", "public sealed class Test : Shader { public Vector4 VertexMain([InstanceId] int id) => default; }")]
    [InlineData("BLSHADER0004", "public struct V { public Vector4 A; } public sealed class Test : Shader { public Vector4 VertexMain(V a, V b) => default; }")]
    [InlineData("BLSHADER0004", "public sealed class Test : Shader { public Vector4 FragmentMain(float x) => default; }")]
    [InlineData("BLSHADER0005", "public sealed class Test : Shader { public float FragmentMain() => 1; }")]
    [InlineData("BLSHADER0005", "public struct V { public Vector4 A; } public sealed class Test : Shader { public V VertexMain() => default; }")]
    [InlineData("BLSHADER0005", "public struct O { public Vector4 A; } public sealed class Test : Shader { public O FragmentMain() => default; }")]
    [InlineData("BLSHADER0005", "public struct O { public Vector4 A; public float B; } public sealed class Test : Shader { public O FragmentMain() => default; }")]
    [InlineData("BLSHADER0005", "public struct O { public Vector4 A; [Depth] public Vector4 B; } public sealed class Test : Shader { public O FragmentMain() => default; }")]
    [InlineData("BLSHADER0005", "public struct O { [Position] public Vector4 A; [Depth] public float B; } public sealed class Test : Shader { public O FragmentMain() => default; }")]
    [InlineData("BLSHADER0006", "public struct V { [Position] public Vector4 A; [Depth] public float B; } public sealed class Test : Shader { public V VertexMain() => default; }")]
    [InlineData("BLSHADER0006", "public struct O { public Vector4 A; [Depth] public float B; } public sealed class Test : Shader { public O FragmentMain(O input) => input; }")]
    [InlineData("BLSHADER0027", "public sealed class Test(TextureCube t, WritableTexture2D w) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() => w.Write(default, t.Sample(Vector3.One)); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2DArray t) : Shader { public Vector4 FragmentMain() { var x = t; return x.Sample(Vector2.Zero, 0); } }")]
    [InlineData("BLSHADER0006", "public struct V { [Position] public Vector3 A; } public sealed class Test : Shader { public V VertexMain() => default; }")]
    [InlineData("BLSHADER0006", "public struct V { [Position] public Vector4 A; public Matrix4x4 B; } public sealed class Test : Shader { public V VertexMain() => default; }")]
    [InlineData("BLSHADER0004", "public sealed class Test : Shader { [ThreadsPerGroup(64)] public void ComputeMain(uint id) { } }")]
    [InlineData("BLSHADER0004", "public sealed class Test : Shader { [ThreadsPerGroup(64)] public void ComputeMain([ThreadId] int id) { } }")]
    [InlineData("BLSHADER0005", "public sealed class Test : Shader { [ThreadsPerGroup(64)] public float ComputeMain() => 1; }")]
    [InlineData("BLSHADER0007", "public sealed class Test : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { } public Vector4 FragmentMain() => default; }")]
    [InlineData("BLSHADER0008", "public sealed class Test : Shader { public void ComputeMain() { } }")]
    [InlineData("BLSHADER0008", "public sealed class Test : Shader { [ThreadsPerGroup(0)] public void ComputeMain() { } }")]
    [InlineData("BLSHADER0008", "public sealed class Test : Shader { [ThreadsPerGroup(1025)] public void ComputeMain() { } }")]
    [InlineData("BLSHADER0011", "public sealed class Test([ComputeUniforms, VertexUniforms] float x) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { } }")]
    [InlineData("BLSHADER0014", "public sealed class Test([FragmentUniforms] uint x, WritableStorageBuffer<uint> b) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { b[0] = x; } }")]
    [InlineData("BLSHADER0022", "public sealed class Test(WritableStorageBuffer<uint> b) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { for (var i = 0; i < 2; b[i] = 1) { i++; } } }")]
    [InlineData("BLSHADER0027", "public sealed class Test(WritableStorageBuffer<float> b) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { b[0] = Ddx(1f); } }")]
    [InlineData("BLSHADER0004", "public sealed class Test : Shader { [ThreadsPerGroup(8, 8)] public void ComputeMain([ThreadId] uint id) { } }")]
    [InlineData("BLSHADER0008", "public sealed class Test : Shader { [ThreadsPerGroup(8, 0)] public void ComputeMain() { } }")]
    [InlineData("BLSHADER0008", "public sealed class Test : Shader { [ThreadsPerGroup(64, 32)] public void ComputeMain() { } }")]
    [InlineData("BLSHADER0027", "public sealed class Test(Texture2D t, WritableStorageBuffer<Vector4> b) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { b[0] = t.Sample(Vector2.Zero); } }")]
    [InlineData("BLSHADER0027", "public sealed class Test(Texture2D t, WritableTexture2D w) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() => w.Write(default, Get(t)); private static Vector4 Get(Texture2D t) => t.Sample(Vector2.Zero); }")]
    [InlineData("BLSHADER0031", "public sealed class Test(StorageTexture2D t) : Shader { public Vector4 VertexMain() => t.Read(default); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(StorageTexture2D t) : Shader { public Vector4 FragmentMain() { var x = t; return x.Read(default); } }")]
    [InlineData("BLSHADER0031", "public sealed class Test(WritableTexture2D w) : Shader { public Vector4 FragmentMain() { w.Write(default, default); return default; } }")]
    [InlineData("BLSHADER0032", "public sealed class Test(WritableTexture2D w) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() => w.Write(default, w.GetPixel(default)); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(WritableTexture2D w) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { var x = w; x.Write(default, default); } }")]
    [InlineData("BLSHADER0031", "public sealed class Test(WritableStorageBuffer<float> b) : Shader { public Vector4 VertexMain() { b[0] = 1; return default; } }")]
    [InlineData("BLSHADER0032", "public sealed class Test(WritableStorageBuffer<float> b) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { var x = b; x[0] = 1; } }")]
    [InlineData("BLSHADER0033", "public sealed class Test(WritableStorageBuffer<bool> b) : Shader { [ThreadsPerGroup(64)] public void ComputeMain() { b[0] = true; } }")]
    [InlineData("BLSHADER0011", "public sealed class Test(float x) : Shader { public Vector4 FragmentMain() => new(x); }")]
    [InlineData("BLSHADER0012", "public sealed class Test([FragmentUniforms] bool x) : Shader { public Vector4 FragmentMain() => default; }")]
    [InlineData("BLSHADER0013", "public struct U { public Vector3 A; public Vector2 B; } public sealed class Test([FragmentUniforms] U u) : Shader { public Vector4 FragmentMain() => default; }")]
    [InlineData("BLSHADER0014", "public sealed class Test([VertexUniforms] float x) : Shader { public Vector4 FragmentMain() => new(x); }")]
    [InlineData("BLSHADER0021", "public sealed class Test : Shader { public Vector4 FragmentMain() { double x = 1; return default; } }")]
    [InlineData("BLSHADER0022", "public sealed class Test : Shader { public Vector4 FragmentMain() { try { return default; } finally { } } }")]
    [InlineData("BLSHADER0023", "public sealed class Test : Shader { public Vector4 FragmentMain() => new(A(1)); private static float A(float x) => A(x); }")]
    [InlineData("BLSHADER0024", "public sealed class Test : Shader { private float _x; public Vector4 FragmentMain() => new(_x); }")]
    [InlineData("BLSHADER0025", "public struct Empty; public sealed class Test : Shader { public Vector4 FragmentMain() { var x = new Empty(); return default; } }")]
    [InlineData("BLSHADER0026", "public struct S { public float A; public void Change() { A = 1; } } public sealed class Test : Shader { public Vector4 FragmentMain() { var s = new S(); s.Change(); return new(s.A); } }")]
    [InlineData("BLSHADER0026", "public struct S { public float A; public void Change() { this = default; } } public sealed class Test : Shader { public Vector4 FragmentMain() { var s = new S(); s.Change(); return new(s.A); } }")]
    [InlineData("BLSHADER0026", "public struct S { public float A; public void Change() { A++; } } public sealed class Test : Shader { public Vector4 FragmentMain() { var s = new S(); s.Change(); return new(s.A); } }")]
    [InlineData("BLSHADER0026", "public struct S { public float A; public void Change() { Set(ref A); } private static void Set(ref float a) { a = 1; } } public sealed class Test : Shader { public Vector4 FragmentMain() { var s = new S(); s.Change(); return new(s.A); } }")]
    [InlineData("BLSHADER0027", "public sealed class Test : Shader { public Vector4 VertexMain() { Discard(); return default; } }")]
    [InlineData("BLSHADER0027", "public sealed class Test : Shader { public Vector4 VertexMain([VertexId] uint id) => Get(id); private static Vector4 Get(float x) => new(Ddx(x)); }")]
    [InlineData("BLSHADER0011", "public sealed class Test([FragmentUniforms] Texture2D t) : Shader { public Vector4 FragmentMain() => t.Sample(Vector2.Zero); }")]
    [InlineData("BLSHADER0031", "public sealed class Test(Texture2D t) : Shader { public Vector4 VertexMain() => t.Sample(Vector2.Zero); }")]
    [InlineData("BLSHADER0031", "public sealed class Test(Texture2D t) : Shader { public Vector4 VertexMain() => Get(t); private static Vector4 Get(Texture2D t) => t.Sample(Vector2.Zero); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2D t) : Shader { public Vector4 FragmentMain() { var x = t; return x.Sample(Vector2.Zero); } }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2D a, Texture2D b) : Shader { public Vector4 FragmentMain() => (1 > 2 ? a : b).Sample(Vector2.Zero); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2D t) : Shader { public Vector4 FragmentMain() => Get().Sample(Vector2.Zero); private Texture2D Get() => t; }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2D t) : Shader { public Vector4 FragmentMain() => Get(null!); private static Vector4 Get(Texture2D t) => t.Sample(Vector2.Zero); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2D t) : Shader { public Vector4 FragmentMain() => new(t.IsLinear ? 1 : 0); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2D t) : Shader { public Vector4 FragmentMain() { var x = new Texture2D(1, 1, default); return default; } }")]
    [InlineData("BLSHADER0032", "public struct S { public Texture2D T; } public sealed class Test(Texture2D t) : Shader { public Vector4 FragmentMain() { S s; s.T = t; return default; } }")]
    [InlineData("BLSHADER0032", "public sealed class Test(Texture2D a, Texture2D b) : Shader { public Vector4 FragmentMain() { a = b; return default; } }")]
    [InlineData("BLSHADER0011", "public sealed class Test([VertexUniforms] StorageBuffer<float> b) : Shader { public Vector4 VertexMain() => new(b[0]); }")]
    [InlineData("BLSHADER0031", "public sealed class Test(StorageBuffer<float> b) : Shader { public Vector4 FragmentMain() => new(b[0]); }")]
    [InlineData("BLSHADER0031", "public sealed class Test(StorageBuffer<float> b) : Shader { public Vector4 FragmentMain() => Get(b); private static Vector4 Get(StorageBuffer<float> b) => new(b[0]); }")]
    [InlineData("BLSHADER0032", "public sealed class Test(StorageBuffer<float> b) : Shader { public Vector4 VertexMain() { var x = b; return new(x[0]); } }")]
    [InlineData("BLSHADER0032", "public sealed class Test(StorageBuffer<float> a, StorageBuffer<float> b) : Shader { public Vector4 VertexMain() => new((1 > 2 ? a : b)[0]); }")]
    [InlineData("BLSHADER0033", "public sealed class Test(StorageBuffer<bool> b) : Shader { public Vector4 VertexMain() => new(b[0] ? 1 : 0); }")]
    [InlineData("BLSHADER0033", "public struct S { public float A; public bool B; } public sealed class Test(StorageBuffer<S> b) : Shader { public Vector4 VertexMain() => new(b[0].A); }")]
    [InlineData("BLSHADER0021", "public struct S { public float A; public double B; } public sealed class Test(StorageBuffer<S> b) : Shader { public Vector4 VertexMain() => new(b[0].A); }")]
    public void EachKindOfErrorHasItsOwnId(string id, string code)
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(code));
        Assert.Contains($": error: {id}: ", exception.Message, StringComparison.Ordinal);
        // Only that one
        Assert.DoesNotContain('\n', exception.Message);
    }

    [Fact]
    public void TheReadmeHasEveryId()
    {
        var readme = File.ReadAllText(Path.Combine(GetRepositoryPath(), "src/cs/production/Assetyard/Assetyard.Shaders/README.md"));
        foreach (var descriptor in new ShaderAnalyzer().SupportedDiagnostics)
        {
            Assert.Contains($"| `{descriptor.Id}` |", readme, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EachFunctionHasItsOwnError()
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(
            """
            public struct Wrong { public double Value; }
            public sealed class Test : Shader
            {
                public Vector4 VertexMain() => new(A() + B());
                public Vector4 FragmentMain() => new(C());
                private static float A() => "text".Length;
                private static float B() { var wrong = new Wrong(); return 1; }
                private static float C() { var wrong = new Wrong(); return 1; }
            }
            """));
        var errors = exception.Message.Split(Environment.NewLine);
        Assert.Equal(2, errors.Length);
        // The struct that two functions use is wrong once
        Assert.Contains("a shader can't use double: use float", errors[0], StringComparison.Ordinal);
        Assert.Contains("a shader can't use", errors[1], StringComparison.Ordinal);
    }

    // Editors run the analyzer while the code is being written: here each token is missing once
    [Theory]
    [InlineData(
        """
        public record struct Uniforms(float Time, uint Count);
        public struct Item { public Vector4 Offset; public int Number; }
        public sealed class Test([ComputeUniforms] Uniforms uniforms, StorageBuffer<Vector4> offsets, WritableStorageBuffer<Item> items, WritableStorageBuffer<uint> counts) : Shader
        {
            [ThreadsPerGroup(64)]
            public void ComputeMain([ThreadId] uint id)
            {
                if (id >= uniforms.Count) { return; }
                var item = items[id];
                item.Offset += offsets[id] * uniforms.Time;
                items[id] = item;
                counts[0] += 2;
                counts[1]++;
                Clear(counts, (int)id);
            }
            private static void Clear(WritableStorageBuffer<uint> buffer, int index) { buffer[index + 2] = 0; }
        }
        """)]
    [InlineData(
        """
        public sealed class Test(Texture2D image, WritableTexture2D result, WritableTexture2D other, [ComputeUniforms] UInt2 size) : Shader
        {
            [ThreadsPerGroup(8, 4)]
            public void ComputeMain([ThreadId] UInt2 id)
            {
                if (id.X >= size.X || id.Y >= size.Y) { return; }
                var position = new Vector2(id.X, id.Y) / new Vector2(size.X, size.Y);
                result.Write(id, image.SampleLevel(position, 0));
                Clear(other, new UInt2(id.Y, id.X));
            }
            private static void Clear(WritableTexture2D texture, UInt2 position) { texture.Write(position, Vector4.Zero); }
        }
        """)]
    [InlineData(
        """
        public record struct Uniforms(float Time, Vector2 Size);
        public struct Item { public Vector4 Offset; public Pair Pair; }
        public struct Pair { public float A; public uint B; }
        public sealed class Test([FragmentUniforms] Uniforms uniforms, [VertexUniforms] Vector4 offset, Texture2D image, StorageBuffer<Item> items) : Shader
        {
            private static readonly Vector3 Tint = new(1, 2, 3);
            public struct Varyings { public Vector2 TexCoord; [Position] public Vector4 Position; }
            public Varyings VertexMain([VertexId] uint id)
            {
                var corner = Vector2.Zero;
                if (id == 1) { corner.X = 2; } else { corner[1] = -2; }
                return new Varyings { TexCoord = corner, Position = new Vector4(corner, 0, 1) + offset + items[id].Offset };
            }
            public Vector4 FragmentMain(Varyings input)
            {
                var sum = 0f;
                for (var i = 0; i < 3; i++) { sum += Get(input.TexCoord, i) * uniforms.Time; }
                while (sum > 1) { sum /= uniforms.Size.Length(); }
                return new Vector4(sum > 0 ? Tint : Vector3.One, 1) * GetColor(image, input.TexCoord);
            }
            private static Vector4 GetColor(Texture2D texture, Vector2 position) => texture.Sample(position);
            private static float Get(Vector2 position, int i) => Sin(position.X + i) * MathF.Sqrt(2);
        }
        """)]
    [InlineData(
        """
        public struct Output { public Vector4 Color; [Depth] public float Depth; }
        public sealed class Test(Texture2DArray images, TextureCube sky, StorageTexture2D pixels) : Shader
        {
            public Output FragmentMain()
            {
                Output output;
                output.Color = images.Sample(Vector2.One, 1u) + Get(sky, images);
                output.Depth = sky.Sample(Vector3.One).X + GetPixel(pixels).X;
                return output;
            }
            private static Vector4 GetPixel(StorageTexture2D texture) => texture.Read(new UInt2(1, 2));
            private static Vector4 Get(TextureCube cube, Texture2DArray layers) => cube.SampleLevel(Vector3.One, 0) * layers.SampleLevel(Vector2.Zero, 2, 0);
        }
        """)]
    public void HalfWrittenCodeOnlyHasTheErrorsOfCSharp(string code)
    {
        Translate(code);
        var compilation = ShaderSource.Compile(Path.Combine(_folder.FullName, "Test.shader.cs"));
        var tree = compilation.SyntaxTrees[0];
        var text = tree.GetText(TestContext.Current.CancellationToken);
        foreach (var token in tree.GetRoot(TestContext.Current.CancellationToken).DescendantTokens().Where(token => token.Span.Length > 0))
        {
            var changedTree = tree.WithChangedText(SourceText.From(text.Replace(token.Span, string.Empty).ToString(), Encoding.UTF8));
            var changed = compilation.ReplaceSyntaxTree(tree, changedTree);
            var hasErrors = changed.GetDiagnostics(TestContext.Current.CancellationToken).Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            foreach (var diagnostic in ShaderSource.Analyze(changed))
            {
                // AD0001 is for an analyzer that crashed
                Assert.True(
                    diagnostic.Id != "AD0001" && (!hasErrors || diagnostic.Severity != DiagnosticSeverity.Error),
                    $"Without '{token}' at {token.GetLocation().GetLineSpan()}: {diagnostic}");
            }
        }
    }

    private static string GetRepositoryPath([CallerFilePath] string path = "")
    {
        return Path.GetFullPath("../../../..", Path.GetDirectoryName(path)!);
    }

    private void WriteEditorConfig(string option)
    {
        File.WriteAllText(Path.Combine(_folder.FullName, ".editorconfig"), $"root = true\n\n[*.cs]\n{option}\n");
    }

    private string? GetWarnings(string code)
    {
        return Translate(
            $$"""
              public struct Pair { public float A; public float B; }
              public sealed class Test : Shader { public Vector4 FragmentMain() => new(Get(1));

                  private static float Get(float x) { {{code}} }
              }
              """).Warnings;
    }

    private (string Hlsl, string? Warnings) Translate(string code, string directive = "#:property OutputType=Library")
    {
        var path = Path.Combine(_folder.FullName, "Test.shader.cs");
        File.WriteAllText(path, $"{directive}\nusing System.Numerics;\nusing bottlenoselabs.Assetyard.Shaders;\n\n{code}");
        return ShaderSource.Translate(path);
    }
}
