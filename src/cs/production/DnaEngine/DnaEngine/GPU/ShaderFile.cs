// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed record ShaderFile(IReadOnlyList<ShaderFile.Stage> Stages)
{
    public const string Extension = ".shader";

    public const int Version = 2;

    private const int MaximumStageCount = 3;
    private const int MaximumCodeCount = 32;
    private const int MaximumUniformBufferCount = 16;

    private static ReadOnlySpan<byte> Magic => "SHDR"u8;

    public static ShaderFile Read(byte[] data)
    {
        if (!data.AsSpan().StartsWith(Magic))
        {
            throw new InvalidDataException("It isn't a cooked shader.");
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(data, writable: false), Encoding.UTF8);
            reader.BaseStream.Position = Magic.Length;
            var version = reader.ReadInt32();
            if (version != Version)
            {
                throw new InvalidDataException(
                    $"It's a cooked shader of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook it again.");
            }

            var stages = new Stage[ReadCount(reader, MaximumStageCount)];
            for (var i = 0; i < stages.Length; i++)
            {
                stages[i] = ReadStage(reader, data);
            }

            return new ShaderFile(stages);
        }
        catch (Exception exception) when (exception is EndOfStreamException or FormatException)
        {
            throw new InvalidDataException("The cooked shader is damaged.", exception);
        }
    }

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(Stages.Count);
        foreach (var stage in Stages)
        {
            writer.Write((int)stage.Kind);
            writer.Write(stage.EntryPoint);
            var counts = stage.Counts;
            writer.Write(counts.Samplers);
            writer.Write(counts.StorageTextures);
            writer.Write(counts.StorageBuffers);
            writer.Write(counts.WritableStorageTextures);
            writer.Write(counts.WritableStorageBuffers);
            writer.Write(counts.UniformBuffers);
            writer.Write(counts.ThreadsX);
            writer.Write(counts.ThreadsY);
            writer.Write(counts.ThreadsZ);
            writer.Write(stage.UniformSizes.Count);
            foreach (var size in stage.UniformSizes)
            {
                writer.Write(size);
            }

            writer.Write(stage.Codes.Count);
            foreach (var code in stage.Codes)
            {
                writer.Write((int)code.Format);
                writer.Write(code.Data.Length);
                writer.Write(code.Data.Span);
            }
        }
    }

    private static Stage ReadStage(BinaryReader reader, byte[] data)
    {
        var kind = (ShaderFileStage)reader.ReadInt32();
        var entryPoint = reader.ReadString();
        var counts = new ShaderFileCounts
        {
            Samplers = reader.ReadUInt32(),
            StorageTextures = reader.ReadUInt32(),
            StorageBuffers = reader.ReadUInt32(),
            WritableStorageTextures = reader.ReadUInt32(),
            WritableStorageBuffers = reader.ReadUInt32(),
            UniformBuffers = reader.ReadUInt32(),
            ThreadsX = reader.ReadUInt32(),
            ThreadsY = reader.ReadUInt32(),
            ThreadsZ = reader.ReadUInt32()
        };
        var uniformSizes = new int[ReadCount(reader, MaximumUniformBufferCount)];
        for (var i = 0; i < uniformSizes.Length; i++)
        {
            uniformSizes[i] = reader.ReadInt32();
        }

        var codes = new Code[ReadCount(reader, MaximumCodeCount)];
        for (var i = 0; i < codes.Length; i++)
        {
            var format = (ShaderFileFormat)reader.ReadInt32();
            var length = ReadCount(reader, data.Length);
            var start = (int)reader.BaseStream.Position;
            if (length > data.Length - start)
            {
                throw new EndOfStreamException();
            }

            codes[i] = new Code(format, data.AsMemory(start, length));
            reader.BaseStream.Position = start + length;
        }

        return new Stage(kind, entryPoint, counts, uniformSizes, codes);
    }

    private static int ReadCount(BinaryReader reader, int maximum)
    {
        var count = reader.ReadInt32();
        return count >= 0 && count <= maximum ? count : throw new FormatException();
    }

    internal sealed record Stage(
        ShaderFileStage Kind,
        string EntryPoint,
        ShaderFileCounts Counts,
        IReadOnlyList<int> UniformSizes,
        IReadOnlyList<Code> Codes);

    internal sealed record Code(ShaderFileFormat Format, ReadOnlyMemory<byte> Data);
}

internal enum ShaderFileStage
{
    Vertex = 0,
    Fragment = 1,
    Compute = 2
}

internal enum ShaderFileFormat
{
    Spirv = 1 << 1,
    Dxil = 1 << 3,
    Msl = 1 << 4
}

internal readonly record struct ShaderFileCounts
{
    public uint Samplers { get; init; }

    public uint StorageTextures { get; init; }

    public uint StorageBuffers { get; init; }

    public uint WritableStorageTextures { get; init; }

    public uint WritableStorageBuffers { get; init; }

    public uint UniformBuffers { get; init; }

    public uint ThreadsX { get; init; }

    public uint ThreadsY { get; init; }

    public uint ThreadsZ { get; init; }
}
