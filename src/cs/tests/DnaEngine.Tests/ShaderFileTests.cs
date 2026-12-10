// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class ShaderFileTests
{
    private static readonly ShaderFileCounts Counts = new()
    {
        Samplers = 1,
        StorageTextures = 2,
        StorageBuffers = 3,
        WritableStorageTextures = 4,
        WritableStorageBuffers = 5,
        UniformBuffers = 6,
        ThreadsX = 7,
        ThreadsY = 8,
        ThreadsZ = 9
    };

    [Fact]
    public void ReadsWhatWasWritten()
    {
        Assert.True(ShaderFile.TryRead(Write(), out var file, out var error), error);

        Assert.Equal([ShaderFileStage.Vertex, ShaderFileStage.Compute], file.Stages.Select(stage => stage.Kind));
        Assert.Equal(["VertexMain", "ComputeMain"], file.Stages.Select(stage => stage.EntryPoint));
        Assert.Equal([default, Counts], file.Stages.Select(stage => stage.Counts));
        Assert.Equal([64, 0, 12], file.Stages[0].UniformSizes);
        Assert.Empty(file.Stages[1].UniformSizes);
        Assert.Equal([ShaderFileFormat.Spirv, ShaderFileFormat.Msl], file.Stages[0].Codes.Select(code => code.Format));
        Assert.Equal([1, 2, 3], file.Stages[0].Codes[0].Data.ToArray());
        Assert.Equal([4], file.Stages[0].Codes[1].Data.ToArray());
        Assert.Equal([5, 6], Assert.Single(file.Stages[1].Codes).Data.ToArray());
    }

    [Fact]
    public void AFileThatEndsTooSoonIsDamaged()
    {
        var data = Write();
        for (var length = 0; length < data.Length; length++)
        {
            Assert.False(ShaderFile.TryRead(data.AsMemory(0, length), out _, out var error));
            Assert.NotEmpty(error);
        }
    }

    [Fact]
    public void NumbersThatCannotBeRightAreDamage()
    {
        var data = Write();
        data.AsSpan(8, 4).Fill(0xFF);

        Assert.False(ShaderFile.TryRead(data, out _, out var error));
        Assert.Equal("The cooked shader is damaged.", error);
    }

    [Fact]
    public void AnotherVersionSaysToCookAgain()
    {
        var data = Write();
        data[4]++;

        Assert.False(ShaderFile.TryRead(data, out _, out var error));
        Assert.Contains("cook it again", error, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatsAreTheSameAsSdls()
    {
        Assert.Equal((int)GpuShaderFormats.SPIRV, (int)ShaderFileFormat.Spirv);
        Assert.Equal((int)GpuShaderFormats.DXIL, (int)ShaderFileFormat.Dxil);
        Assert.Equal((int)GpuShaderFormats.MSL, (int)ShaderFileFormat.Msl);
    }

    [Theory]
    [InlineData(68, 68, true)]
    [InlineData(80, 68, true)]
    [InlineData(72, 68, false)]
    [InlineData(64, 68, false)]
    [InlineData(96, 68, false)]
    [InlineData(64, 64, true)]
    [InlineData(80, 64, false)]
    public void UniformDataIsAsLargeAsTheShadersOrPadded(
        int pushedSize,
        int size,
        bool isRight)
    {
        Assert.Equal(isRight, GpuDevice.IsUniformSizeRight(pushedSize, size));
    }

    private static byte[] Write()
    {
        var file = new ShaderFile(
        [
            new ShaderFile.Stage(
                ShaderFileStage.Vertex,
                "VertexMain",
                default,
                [64, 0, 12],
                [new ShaderFile.Code(ShaderFileFormat.Spirv, new byte[] { 1, 2, 3 }), new ShaderFile.Code(ShaderFileFormat.Msl, new byte[] { 4 })]),
            new ShaderFile.Stage(
                ShaderFileStage.Compute,
                "ComputeMain",
                Counts,
                [],
                [new ShaderFile.Code(ShaderFileFormat.Dxil, new byte[] { 5, 6 })])
        ]);
        using var stream = new MemoryStream();
        file.Write(stream);
        return stream.ToArray();
    }
}
