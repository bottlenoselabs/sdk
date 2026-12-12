// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.RegularExpressions;

namespace bottlenoselabs.Assetyard.Tests;

public sealed partial class ShaderTranslatorTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("assetyard-tests-");

    public void Dispose()
    {
        _folder.Delete(recursive: true);
    }

    [Theory]
    [InlineData("float a = 1; int i = 2; return a + i * 3;", "return (a + ((float)((i * 3))));")]
    [InlineData("float a = 1; return (a + 2) * -a;", "return ((a + 2.0f) * (-a));")]
    [InlineData("var i = 7; return i / 2;", "return ((float)((i / 2)));")]
    [InlineData("uint i = 7; return i >> 1;", "return ((float)((i >> 1)));")]
    [InlineData("return 1e-30f;", "return 1E-30f;")]
    [InlineData("return float.PositiveInfinity;", "return asfloat(2139095040u);")]
    [InlineData("var v = new Vector3(1, 2, 3); return v.Y;", "float3 v = float3(1.0f, 2.0f, 3.0f);")]
    [InlineData("var v = new Vector4(Vector3.One, 2); return v.W;", "float4 v = float4(((float3)1), 2.0f);")]
    [InlineData("var v = Vector2.UnitY; return v.X;", "float2 v = float2(0.0f, 1.0f);")]
    [InlineData("var v = Vector4.One; return v.XYZ.YZ.X;", "return v.xyz.yz.x;")]
    [InlineData("var v = Vector3.One; v.X = 2; v *= 3; return v[1];", "v *= 3.0f;")]
    [InlineData("var v = Vector3.One; return v == Vector3.Zero ? 1 : 0;", "(all(v == ((float3)0)) ? 1 : 0)")]
    [InlineData("var v = Vector3.One; return v != Vector3.Zero ? 1 : 0;", "(any(v != ((float3)0)) ? 1 : 0)")]
    [InlineData("return Saturate(MathF.Sqrt(2) + Vector3.Dot(Vector3.One, Vector3.One));", "return saturate((sqrt(2.0f) + dot(((float3)1), ((float3)1))));")]
    [InlineData("var v = Vector3.One; return v.Length() + v.LengthSquared();", "return (length(v) + dot(v, v));")]
    [InlineData("return Lerp(amount: 0.5f, a: 1, b: 2);", "return lerp(1.0f, 2.0f, 0.5f);")]
    [InlineData("Discard(); return 1;", "clip(-1.0f);")]
    [InlineData("var v = Ddx(Vector3.One) + Ddy(Vector3.One); return v.X;", "float3 v = (ddx(((float3)1)) + ddy(((float3)1)));")]
    [InlineData("var v = new UInt4(1, 2, 3, 4); return v.W;", "uint4 v = uint4(1u, 2u, 3u, 4u);")]
    [InlineData("var v = new UInt4(); v.Y = 2; var i = 1; return v[i] + v.Z;", "return ((float)((v[i] + v.z)));")]
    [InlineData("var v = new UInt4(); return v == default ? 1 : 0;", "(all(v == ((uint4)0)) ? 1 : 0)")]
    [InlineData("var v = new UInt2(1, 2); v.X = 3; return v.X + v[1];", "return ((float)((v.x + v[1])));")]
    [InlineData("var v = new UInt2(1, 2); return v == default ? 1 : 0;", "(all(v == ((uint2)0)) ? 1 : 0)")]
    [InlineData("var m = Matrix4x4.Identity; var n = m * m; return n.M11;", "float4x4 n = mul(m, m);")]
    [InlineData("var m = Matrix4x4.Identity; m *= m; return m.M11;", "m = mul(m, m);")]
    [InlineData("var m = Matrix4x4.Identity; m *= 2; return m.M11;", "m *= 2.0f;")]
    [InlineData("var m = Matrix4x4.Identity * 2; return m.M34;", "return m._34;")]
    [InlineData("var m = Matrix4x4.Identity; return m == -m ? 1 : 0;", "all(m == (-m))")]
    [InlineData("var m = Matrix4x4.Identity; var v = Vector4.Transform(Vector4.One, m); return v.X;", "mul(((float4)1), m);")]
    [InlineData("var m = Matrix4x4.Identity; var v = Vector4.Transform(Vector3.One, m); return v.X;", "mul(float4(((float3)1), 1.0f), m);")]
    [InlineData("var m = Matrix4x4.Identity; var v = Vector4.Transform(Vector2.One, m); return v.X;", "mul(float4(((float2)1), 0.0f, 1.0f), m);")]
    [InlineData("var m = Matrix4x4.Identity; var v = Vector3.Transform(Vector3.One, m); return v.X;", "mul(float4(((float3)1), 1.0f), m).xyz;")]
    [InlineData("var m = Matrix4x4.Identity; var v = Vector3.TransformNormal(Vector3.One, m); return v.X;", "mul(float4(((float3)1), 0.0f), m).xyz;")]
    [InlineData("var m = Matrix4x4.Identity; var v = Vector2.TransformNormal(Vector2.One, m); return v.X;", "mul(float4(((float2)1), 0.0f, 0.0f), m).xy;")]
    [InlineData("var m = Matrix4x4.Identity; m.Translation = Vector3.One; return m[3, 1] + m[2].X + m.W.Y;", "return ((m[3][1] + m[2].x) + m[3].y);")]
    [InlineData("var m = Matrix4x4.Transpose(Matrix4x4.Identity); return m.GetDeterminant();", "return determinant(m);")]
    [InlineData("var a = 0f; while (a < 2) { a++; if (a == 1) { continue; } break; } return a;", "while ((a < 2.0f))")]
    [InlineData("var a = 0f; do { a += 1; } while (a < 2); return a;", "while ((a < 2.0f));")]
    [InlineData("for (int i = 0, j = 9; i < j; i++, j--) { } return 0;", "for (; (i < j); i++, j--)")]
    [InlineData("float sample = 1; float dot = 2; return sample + dot;", "return (sample_ + dot_);")]
    public void TranslatesCode(string code, string expected)
    {
        Assert.Contains(expected, TranslateCode(code), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("double a = 1; return (float)a;", "a shader can't use double: use float")]
    [InlineData("var a = new int[2]; return a[0];", "a shader can't use int[]")]
    [InlineData("var a = \"text\"; return a.Length;", "a shader can't use string")]
    [InlineData("return new Random().NextSingle();", "a shader can't use this C#: new Random().NextSingle()")]
    [InlineData("foreach (var c in \"a\") { } return 0;", "a shader can't use this C#: foreach")]
    [InlineData("try { return 0; } finally { }", "a shader can't use this C#: try")]
    [InlineData("float F() { return 1; } return F();", "a shader can't use this C#: float F()")]
    [InlineData("float a; var b = a = 1; return b;", "a shader can't use this C#: a = 1")]
    [InlineData("return MathF.Cbrt(1);", "a shader can't use this C#: MathF.Cbrt(1)")]
    [InlineData("return Matrix4x4.Invert(Matrix4x4.Identity, out var m) ? m.M11 : 0;", "a shader can't use this C#: Matrix4x4.Invert(Matrix4x4.Identity, out var m)")]
    [InlineData("return Matrix4x4.CreateRotationX(1).M11;", "a shader can't use this C#: Matrix4x4.CreateRotationX(1)")]
    [InlineData("return Vector3.Transform(Vector3.One, Quaternion.Identity).X;", "a shader can't use System.Numerics.Quaternion")]
    [InlineData("return undefined;", "CS0103")]
    public void SaysWhichCodeAShaderCannotHave(string code, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => TranslateCode(code));
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
        Assert.Matches(@"Test\.shader\.cs:8:\d+: error: ", exception.Message);
    }

    [Fact]
    public void UniformsHaveTheLayoutOfTheStruct()
    {
        var hlsl = Translate(
            """
            public record struct First(float Time, Vector3 Color, Vector2 Size, uint Count);
            public struct Second { public Vector4 A; public float B { get; set; } }
            public sealed class Test([FragmentUniforms] First first, [VertexUniforms] Second second, [FragmentUniforms] Vector2 third) : Shader
            {
                public Vector4 VertexMain() => second.A * second.B;
                public Vector4 FragmentMain() => new(first.Color * first.Time, third.X);
            }
            """);

        Assert.Contains("cbuffer FragmentUniforms0 : register(b0, space3)", hlsl, StringComparison.Ordinal);
        Assert.Contains("float first_Time : packoffset(c0.x);", hlsl, StringComparison.Ordinal);
        Assert.Contains("float3 first_Color : packoffset(c0.y);", hlsl, StringComparison.Ordinal);
        Assert.Contains("float2 first_Size : packoffset(c1.x);", hlsl, StringComparison.Ordinal);
        Assert.Contains("uint first_Count : packoffset(c1.z);", hlsl, StringComparison.Ordinal);
        Assert.Contains("cbuffer VertexUniforms0 : register(b0, space1)", hlsl, StringComparison.Ordinal);
        Assert.Contains("float second_B : packoffset(c1.x);", hlsl, StringComparison.Ordinal);
        Assert.Contains("cbuffer FragmentUniforms1 : register(b1, space3)", hlsl, StringComparison.Ordinal);
        Assert.Contains("return float4((first_Color * first_Time), third.x);", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void MatricesInUniformsHaveTheirRowsAsInMemory()
    {
        var hlsl = Translate(
            """
            public record struct Uniforms(Matrix4x4 World, Matrix4x4 ViewProjection, float Time);
            public sealed class Test([VertexUniforms] Uniforms uniforms, [VertexUniforms] Matrix4x4 other) : Shader
            {
                public Vector4 VertexMain() => Vector4.Transform(Vector3.One, uniforms.World * uniforms.ViewProjection * other);
            }
            """);
        Assert.Contains("row_major float4x4 uniforms_World : packoffset(c0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("row_major float4x4 uniforms_ViewProjection : packoffset(c4);", hlsl, StringComparison.Ordinal);
        Assert.Contains("float uniforms_Time : packoffset(c8.x);", hlsl, StringComparison.Ordinal);
        Assert.Contains("mul(float4(((float3)1), 1.0f), mul(mul(uniforms_World, uniforms_ViewProjection), other))", hlsl, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Vector3 A, Vector2 B", "B is at byte 12 and goes across a multiple of 16 bytes")]
    [InlineData("bool A", "a bool can't be in uniforms: use a uint")]
    [InlineData("float A, Matrix4x4 B", "B is a matrix at byte 4, and GPUs need those at a multiple of 16 bytes: put matrices first")]
    [InlineData("double A", "a struct in a struct can't be in uniforms yet")]
    public void SaysWhichUniformsGpusCannotRead(string fields, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(
            $$"""
              public record struct Uniforms({{fields}});
              public sealed class Test([FragmentUniforms] Uniforms uniforms) : Shader
              {
                  public Vector4 FragmentMain() => default;
              }
              """));
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AStageCannotReadTheUniformsOfTheOther()
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(
            """
            public sealed class Test([FragmentUniforms] Vector4 color) : Shader
            {
                public Vector4 VertexMain() => GetColor();
                public Vector4 FragmentMain() => GetColor();
                private Vector4 GetColor() => color;
            }
            """));
        Assert.Contains("color has the uniforms of the Fragment stage, and this is used in the Vertex stage", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TexturesHaveTheirSampler()
    {
        var hlsl = Translate(
            """
            public sealed class Test(Texture2D baseColor, [FragmentUniforms] Vector4 tint, Texture2D normal) : Shader
            {
                public Vector4 FragmentMain() => baseColor.Sample(tint.XY) + normal.Sample(texCoord: tint.ZW);
            }
            """);
        Assert.Contains("Texture2D<float4> baseColor : register(t0, space2);\nSamplerState baseColor_Sampler : register(s0, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> normal : register(t1, space2);\nSamplerState normal_Sampler : register(s1, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("return (baseColor.Sample(baseColor_Sampler, tint.xy) + normal.Sample(normal_Sampler, tint.zw));", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void FunctionsTakeTextures()
    {
        var hlsl = Translate(
            """
            public sealed class Test(Texture2D baseColor) : Shader
            {
                public Vector4 FragmentMain() => Get(0.5f, baseColor);
                private static Vector4 Get(float x, Texture2D texture) => Sample(position: new Vector2(x), texture: (texture));
                private static Vector4 Sample(Texture2D texture, Vector2 position) => texture.Sample(position);
            }
            """);
        Assert.Contains("return Get(0.5f, baseColor, baseColor_Sampler);", hlsl, StringComparison.Ordinal);
        Assert.Contains("float4 Get(float x, Texture2D<float4> texture_, SamplerState texture__Sampler)", hlsl, StringComparison.Ordinal);
        Assert.Contains("return Sample(texture_, texture__Sampler, ((float2)(x)));", hlsl, StringComparison.Ordinal);
        Assert.Contains("return texture_.Sample(texture__Sampler, position);", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void VertexMainTakesTheVertexAndItsNumbers()
    {
        var hlsl = Translate(
            """
            public record struct Vertex(Vector3 Position);
            public sealed class Test : Shader
            {
                public Vector4 VertexMain(Vertex vertex, [VertexId] uint id, [InstanceId] uint instanceId) => new(vertex.Position * id, instanceId);
            }
            """);
        Assert.Contains("uint id : SV_VertexID, uint instanceId : SV_InstanceID) : SV_Position", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void StorageBuffersHaveTheLayoutOfTheStruct()
    {
        var hlsl = Translate(
            """
            public struct Pair { public Vector2 A; public int B; }
            public record struct Item(Vector3 Position, Pair Pair, uint Index, Matrix4x4 Transform);
            public sealed class Test(StorageBuffer<Item> items, Texture2D image, StorageBuffer<Vector3> offsets) : Shader
            {
                public Vector4 VertexMain([VertexId] uint id) => new(items[id].Position + Get(offsets, 2), 1);
                public Vector4 FragmentMain() => image.Sample(Vector2.Zero);
                private static Vector3 Get(StorageBuffer<Vector3> buffer, int index) => buffer[index + 1];
            }
            """);
        Assert.Contains("ByteAddressBuffer items : register(t0, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("ByteAddressBuffer offsets : register(t1, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> image : register(t0, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("result.Position = Load_float3(buffer_, address + 0u);", hlsl, StringComparison.Ordinal);
        Assert.Contains("result.Pair = Load_Pair(buffer_, address + 12u);", hlsl, StringComparison.Ordinal);
        Assert.Contains("result.B = Load_int(buffer_, address + 8u);", hlsl, StringComparison.Ordinal);
        Assert.Contains("result.Index = Load_uint(buffer_, address + 24u);", hlsl, StringComparison.Ordinal);
        Assert.Contains("result.Transform = Load_float4x4(buffer_, address + 28u);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Load_Item(items, ((uint)(id)) * 92u).Position + Get(offsets, 2)", hlsl, StringComparison.Ordinal);
        Assert.Contains("float3 Get(ByteAddressBuffer buffer_, int index)", hlsl, StringComparison.Ordinal);
        Assert.Contains("return Load_float3(buffer_, ((uint)((index + 1))) * 12u);", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void AStorageBufferIsOfTheStageThatUsesIt()
    {
        var hlsl = Translate(
            """
            public sealed class Test(StorageBuffer<Vector3> offsets, Texture2D image, StorageTexture2D pixels, StorageBuffer<Vector4> lights, StorageBuffer<float> weights, StorageBuffer<Vector4> colors, StorageBuffer<float> unused) : Shader
            {
                public Vector4 VertexMain([VertexId] uint id) => new(offsets[id] * weights[id], 1);
                public Vector4 FragmentMain() => image.Sample(Vector2.Zero) + pixels.Read(default) + Get(lights) + colors[1];
                private static Vector4 Get(StorageBuffer<Vector4> buffer) => buffer[0];
            }
            """);
        Assert.Contains("ByteAddressBuffer offsets : register(t0, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("ByteAddressBuffer weights : register(t1, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("ByteAddressBuffer unused : register(t2, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> image : register(t0, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> pixels : register(t1, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("ByteAddressBuffer lights : register(t2, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("ByteAddressBuffer colors : register(t3, space2);", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void AStorageBufferIsForOneStage()
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(
            """
            public sealed class Test(StorageBuffer<float> values) : Shader
            {
                public Vector4 VertexMain([VertexId] uint id) => new(values[id]);
                public Vector4 FragmentMain() => new(Get());
                private float Get() => values[0];
            }
            """));
        Assert.Contains("values is a storage buffer that the Vertex stage uses, and this is used in the Fragment stage: give each stage a storage buffer of its own", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ComputeShadersChangeStorageBuffers()
    {
        var hlsl = Translate(
            """
            public record struct Item(Vector3 Position, Matrix4x4 Transform);
            public sealed class Test([ComputeUniforms] Vector4 offset, WritableStorageBuffer<Item> items, StorageBuffer<float> weights, WritableStorageBuffer<uint> counts, WritableStorageBuffer<Matrix4x4> transforms) : Shader
            {
                [ThreadsPerGroup(64)]
                public void ComputeMain([ThreadId] uint id)
                {
                    var item = items[id];
                    item.Position += offset.XYZ * weights[id];
                    items[id] = item;
                    counts[Next(counts)] -= 2 + id;
                    counts[1]++;
                    transforms[id] *= item.Transform;
                }
                private static uint Next(WritableStorageBuffer<uint> buffer) { buffer[0] = 1; return buffer[0]; }
            }
            """);
        Assert.Contains("cbuffer ComputeUniforms0 : register(b0, space2)", hlsl, StringComparison.Ordinal);
        Assert.Contains("RWByteAddressBuffer items : register(u0, space1);", hlsl, StringComparison.Ordinal);
        Assert.Contains("\nByteAddressBuffer weights : register(t0, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("RWByteAddressBuffer counts : register(u1, space1);", hlsl, StringComparison.Ordinal);
        Assert.Contains("[numthreads(64, 1, 1)]\nvoid ComputeMain(uint id : SV_DispatchThreadID)\n", hlsl, StringComparison.Ordinal);
        Assert.Contains("uint storage_address = ((uint)(id)) * 76u;\n        Store_Item(items, storage_address, item);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Store_float4x4(buffer_, address + 12u, value.Transform);", hlsl, StringComparison.Ordinal);
        Assert.Contains(
            "uint storage_address = ((uint)(Next(counts))) * 4u;\n        Store_uint(counts, storage_address, Load_uint(counts, storage_address) - (2u + id));",
            hlsl,
            StringComparison.Ordinal);
        Assert.Contains("Store_uint(counts, storage_address, Load_uint(counts, storage_address) + 1);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Store_float4x4(transforms, storage_address, mul(Load_float4x4(transforms, storage_address), item.Transform));", hlsl, StringComparison.Ordinal);
        Assert.Contains("uint Next(RWByteAddressBuffer buffer_)", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void ShadersReadTextureArraysAndCubes()
    {
        var hlsl = Translate(
            """
            public sealed class Test(Texture2D image, TextureCube sky, Texture2DArray images) : Shader
            {
                public Vector4 FragmentMain()
                {
                    var color = image.Sample(Vector2.One) + sky.Sample(Vector3.One) + images.Sample(layer: 2, texCoord: Vector2.One);
                    return color + Get(images, sky);
                }
                private static Vector4 Get(Texture2DArray layers, TextureCube cube) => layers.SampleLevel(Vector2.One, 1, 3) + cube.SampleLevel(Vector3.One, 2);
            }
            """);

        Assert.Contains("Texture2D<float4> image : register(t0, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("TextureCube<float4> sky : register(t1, space2);\nSamplerState sky_Sampler : register(s1, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Texture2DArray<float4> images : register(t2, space2);\nSamplerState images_Sampler : register(s2, space2);", hlsl, StringComparison.Ordinal);
        Assert.Contains("sky.Sample(sky_Sampler, ((float3)1))", hlsl, StringComparison.Ordinal);
        Assert.Contains("images.Sample(images_Sampler, float3(((float2)1), (float)(", hlsl, StringComparison.Ordinal);
        Assert.Contains("Get(Texture2DArray<float4> layers, SamplerState layers_Sampler, TextureCube<float4> cube, SamplerState cube_Sampler)", hlsl, StringComparison.Ordinal);
        Assert.Contains("cube.SampleLevel(cube_Sampler, ((float3)1), 2.0f)", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void ShadersReadTexturesWithoutASampler()
    {
        var hlsl = Translate(
            """
            public sealed class Test(StorageTexture2D unused, StorageTexture2D pixels, Texture2D image, Texture2D unusedImage) : Shader
            {
                public Vector4 FragmentMain() => Get(pixels) + pixels.Read(new UInt2(3, 4)) + image.Sample(Vector2.One);
                private static Vector4 Get(StorageTexture2D texture) => texture.Read(new UInt2(1, 2));
            }
            """);

        Assert.Contains(
            "SamplerState unusedImage_Sampler : register(s1, space2);\nTexture2D<float4> unused : register(t2, space2);\nTexture2D<float4> pixels : register(t3, space2);",
            hlsl,
            StringComparison.Ordinal);
        Assert.Contains("Get(Texture2D<float4> texture_)", hlsl, StringComparison.Ordinal);
        Assert.Contains("return texture_[", hlsl, StringComparison.Ordinal);

        hlsl = Translate(
            """
            public sealed class Test(StorageBuffer<float> values, StorageTexture2D pixels, StorageTexture2D unused, Texture2D image, Texture2D unusedImage, WritableStorageBuffer<float> results) : Shader
            {
                [ThreadsPerGroup(64)]
                public void ComputeMain([ThreadId] uint id) => results[id] = values[id] + pixels.Read(new UInt2(id, 0)).X + image.SampleLevel(Vector2.Zero, 0).X;
            }
            """);

        Assert.Contains("image : register(t0, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("\nTexture2D<float4> pixels : register(t1, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("values : register(t2, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("results : register(u0, space1);", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void FragmentMainCanReturnADepthOrNothing()
    {
        var hlsl = Translate(
            """
            public struct Output { [Depth] public float Depth; public Vector4 Color; }
            public sealed class Test : Shader { public Output FragmentMain() => new() { Color = Vector4.One, Depth = 0.5f }; }
            """);
        Assert.Contains("struct Output\n{\n    float Depth : SV_Depth;\n    float4 Color : SV_Target0;\n};", hlsl, StringComparison.Ordinal);
        Assert.Contains("Output FragmentMain()\n", hlsl, StringComparison.Ordinal);

        hlsl = Translate("public sealed class Test : Shader { public void FragmentMain() { Discard(); } }");
        Assert.Contains("void FragmentMain()\n", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void ComputeShadersReadAndWriteTextures()
    {
        var hlsl = Translate(
            """
            public sealed class Test(WritableStorageBuffer<UInt2> last, Texture2D image, WritableTexture2D result, StorageBuffer<UInt2> sizes, Texture2D other, WritableTexture2D second) : Shader
            {
                [ThreadsPerGroup(8, 4)]
                public void ComputeMain([ThreadId] UInt2 id)
                {
                    result.Write(color: image.SampleLevel(Vector2.Zero, 1), position: id);
                    Write(second, other);
                    last[0] = sizes[1];
                }
                private static void Write(WritableTexture2D texture, Texture2D image) => texture.Write(new UInt2(1, 2), image.SampleLevel(Vector2.One, 0));
            }
            """);
        Assert.Contains("[numthreads(8, 4, 1)]\nvoid ComputeMain(uint2 id : SV_DispatchThreadID)\n", hlsl, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> image : register(t0, space0);\nSamplerState image_Sampler : register(s0, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> other : register(t1, space0);\nSamplerState other_Sampler : register(s1, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("[[vk::image_format(\"unknown\")]] RWTexture2D<float4> result : register(u0, space1);", hlsl, StringComparison.Ordinal);
        Assert.Contains("[[vk::image_format(\"unknown\")]] RWTexture2D<float4> second : register(u1, space1);", hlsl, StringComparison.Ordinal);
        Assert.Contains("\nByteAddressBuffer sizes : register(t2, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("RWByteAddressBuffer last : register(u2, space1);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Store_Pixel(result, id, image.SampleLevel(image_Sampler, ((float2)0), 1.0f));", hlsl, StringComparison.Ordinal);
        Assert.Contains("void Write(RWTexture2D<float4> texture_, Texture2D<float4> image, SamplerState image_Sampler)", hlsl, StringComparison.Ordinal);
        Assert.Contains("Store_uint2(last, storage_address, Load_uint2(sizes, ((uint)(1)) * 8u));", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLastUnusedTexturesOfAComputeShaderHaveNoRegister()
    {
        var hlsl = Translate(
            """
            public sealed class Test(Texture2D first, Texture2D image, Texture2D unused, WritableTexture2D unusedWritable, StorageBuffer<float> values, WritableStorageBuffer<float> results) : Shader
            {
                [ThreadsPerGroup(64)]
                public void ComputeMain([ThreadId] uint id) => results[id] = values[id] + image.SampleLevel(Vector2.Zero, 0).X;
            }
            """);
        Assert.Contains("image : register(t1, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("values : register(t2, space0);", hlsl, StringComparison.Ordinal);
        Assert.Contains("results : register(u0, space1);", hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("unused", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void VerticesAndBuffersHaveWholeNumbers()
    {
        var hlsl = Translate(
            """
            public struct Vertex { public Vector3 Position; public UInt4 Joints; }
            public struct Varyings { public UInt4 Joints; [Position] public Vector4 Position; }
            public sealed class Test(StorageBuffer<UInt4> buffer, [FragmentUniforms] UInt4 uniform) : Shader
            {
                public Varyings VertexMain(Vertex vertex) => new() { Joints = buffer[vertex.Joints.X], Position = new Vector4(vertex.Position, 1) };
                public Vector4 FragmentMain(Varyings input) => new(input.Joints.Z + uniform.W);
            }
            """);
        Assert.Contains("uint4 Joints : TEXCOORD1;", hlsl, StringComparison.Ordinal);
        Assert.Contains("nointerpolation uint4 Joints : TEXCOORD0;", hlsl, StringComparison.Ordinal);
        Assert.Contains("uint4 uniform_ : packoffset(c0.x);", hlsl, StringComparison.Ordinal);
        Assert.Contains("return buffer_.Load4(address);", hlsl, StringComparison.Ordinal);
        Assert.Contains("Load_uint4(buffer_, ((uint)(vertex.Joints.x)) * 16u)", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void UsesMethodsAndConstantsOfOtherClasses()
    {
        var hlsl = Translate(
            """
            public static class Colors
            {
                public const float Strength = 2;
                public static readonly Vector3 Tint = new(1, 2, 3);
                public static Vector3 Apply(Vector3 color) => (color * Strength) + Tint;
            }
            public sealed class Test([FragmentUniforms] Vector3 color) : Shader
            {
                public Vector4 FragmentMain() => new(GetColor(), 1);
                private Vector3 GetColor() => Colors.Apply(color);
            }
            """);
        Assert.Contains("static const float3 Tint = float3(1.0f, 2.0f, 3.0f);", hlsl, StringComparison.Ordinal);
        Assert.Contains("return ((color * 2.0f) + Tint);", hlsl, StringComparison.Ordinal);
        Assert.Contains("return Apply(color", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void StructsHaveMethodsAndProperties()
    {
        var hlsl = Translate(
            """
            public struct Ray
            {
                public Vector3 Origin;
                public Vector3 Direction { get; set; }
                public readonly float Length => Direction.Length();
                public readonly Vector3 End { get { return At(Length); } }
                public static Ray Create(Vector3 direction) => new() { Direction = direction };
                public readonly Vector3 At(float self) => Origin + (Direction * self);
                public readonly Ray Moved(Vector3 offset) { var ray = this; ray.Origin += offset; return ray; }
            }
            public sealed class Test : Shader
            {
                private float One => 1;
                public Vector4 FragmentMain() => new(Ray.Create(Vector3.One).Moved(Vector3.UnitX).End, One);
            }
            """);
        Assert.Contains("return float4(Ray_End(Ray_Moved(Create(((float3)1)), float3(1.0f, 0.0f, 0.0f))), One());", hlsl, StringComparison.Ordinal);
        Assert.Contains("float Ray_Length(Ray self)\n{\n    return length(self.Direction);", hlsl, StringComparison.Ordinal);
        Assert.Contains("return Ray_At(self, Ray_Length(self));", hlsl, StringComparison.Ordinal);
        Assert.Contains("float3 Ray_At(Ray self, float self_)\n{\n    return (self.Origin + (self.Direction * self_));", hlsl, StringComparison.Ordinal);
        Assert.Contains("Ray ray = self;\n    ray.Origin += offset;\n    return ray;", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void UniformsHaveMethodsToo()
    {
        var hlsl = Translate(
            """
            public record struct Uniforms(Vector2 Size, float Time) { public readonly float AspectRatio => Size.X / Size.Y; }
            public sealed class Test([FragmentUniforms] Uniforms uniforms) : Shader
            {
                public Vector4 FragmentMain() => new(uniforms.AspectRatio + Get(uniforms));
                private static float Get(Uniforms values) => values.Time;
            }
            """);
        Assert.Contains("Uniforms_AspectRatio(Create_Uniforms(uniforms_Size, uniforms_Time))", hlsl, StringComparison.Ordinal);
        Assert.Contains("Get(Create_Uniforms(uniforms_Size, uniforms_Time))", hlsl, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("new S(1).GetHashCode()")]
    [InlineData("new S(1).Equals(new S(2)) ? 1 : 0")]
    [InlineData("new S(1).Twice")]
    public void StructsOnlyHaveMethodsWithCode(string code)
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(
            $$"""
              public record struct S(float A) { public float Twice { get => field * 2; set; } }
              public sealed class Test : Shader { public Vector4 FragmentMain() => new({{code}}); }
              """));
        Assert.Contains("a shader can't use this C#", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private readonly float _value = 1;", "a shader has no fields of its own")]
    [InlineData("private static float _value = 1;", "a shader can only use static fields that are readonly")]
    public void AShaderHasNoFieldsThatChange(string field, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(
            $$"""
              public sealed class Test : Shader
              {
                  {{field}}
                  public Vector4 FragmentMain() => new(_value);
              }
              """));
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFunctionCannotCallItself()
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate(
            """
            public sealed class Test : Shader
            {
                public Vector4 FragmentMain() => new(A(1));
                private static float A(float value) => B(value);
                private static float B(float value) => A(value);
            }
            """));
        Assert.Contains("calls itself, which GPUs can't do", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FunctionsOfTwoClassesWithTheSameNameStayApart()
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "Other.cs"), "public static class Other { public static float Get() => 2; }");
        var hlsl = Translate(
            """
            public sealed class Test : Shader
            {
                public Vector4 FragmentMain() => new(Get() + Other.Get());
                private static float Get() => 1;
            }
            """,
            "#:include Other.cs");
        Assert.Contains("(Get() + Get_2())", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void SaysWhichIncludeIsMissing()
    {
        var exception = Assert.Throws<InvalidDataException>(() => Translate("public sealed class Test : Shader;", "#:include Missing.cs"));
        Assert.Contains("Missing.cs, which isn't there", exception.Message, StringComparison.Ordinal);
    }

    [GeneratedRegex("^#line .*\n", RegexOptions.Multiline)]
    private static partial Regex LineDirectives();

    private string TranslateCode(string code)
    {
        return Translate(
            $$"""
              public sealed class Test : Shader
              {
                  public Vector4 FragmentMain() => new(Get());
                  private static float Get() { {{code}} }
              }
              """);
    }

    private string Translate(string code, string directive = "#:property OutputType=Library")
    {
        var path = Path.Combine(_folder.FullName, "Test.shader.cs");
        File.WriteAllText(path, $"{directive}\nusing System.Numerics;\nusing bottlenoselabs.Assetyard.Shaders;\n\n{code}");
        return LineDirectives().Replace(ShaderSource.Translate(path).Hlsl, string.Empty);
    }
}
