// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.SDL;

/// <summary>
///     A cooked shader, a <c>.shader</c> file: its stages, each with its code for every GPU driver and the resource counts SDL needs.
///     Assetyard writes them and bottlenoselabs.SDL reads them, both with this source file, so it uses nothing else of either.
/// </summary>
/// <remarks>
///     Little-endian: "SHDR", <see cref="Version" />, and the number of stages. Each stage has its <see cref="ShaderFileStage" />, entry
///     point, the fields of <see cref="ShaderFileCounts" />, the number of uniform sizes, the sizes, and the number of codes. Each code has its <see cref="ShaderFileFormat" />,
///     its length, and its bytes. Numbers have 4 bytes; the entry point is as <see cref="BinaryWriter" /> writes text.
/// </remarks>
internal sealed record ShaderFile(IReadOnlyList<ShaderFile.Stage> Stages)
{
    /// <summary>
    ///     The extension of cooked shaders.
    /// </summary>
    public const string Extension = ".shader";

    /// <summary>
    ///     Change it when what's in the file changes, so a game says that its shaders must be cooked again instead of misreading them.
    /// </summary>
    public const int Version = 2;

    private const int MaximumStageCount = 3;
    private const int MaximumCodeCount = 32;
    private const int MaximumUniformBufferCount = 16;

    private static ReadOnlySpan<byte> Magic => "SHDR"u8;

    /// <summary>
    ///     Reads a file. Throws <see cref="InvalidDataException" /> when it isn't one, is damaged, or has another version.
    /// </summary>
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

    /// <summary>
    ///     Writes the file.
    /// </summary>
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
        // In the order they're written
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

    /// <summary>
    ///     One stage of the shader.
    /// </summary>
    /// <param name="Kind">What it runs for.</param>
    /// <param name="EntryPoint">The name of its function.</param>
    /// <param name="Counts">How many of each resource it uses.</param>
    /// <param name="UniformSizes">The size in bytes of what's in each uniform buffer, by its slot; 0 for a slot it doesn't use.</param>
    /// <param name="Codes">Its code in each format.</param>
    internal sealed record Stage(
        ShaderFileStage Kind,
        string EntryPoint,
        ShaderFileCounts Counts,
        IReadOnlyList<int> UniformSizes,
        IReadOnlyList<Code> Codes);

    /// <summary>
    ///     A stage's code in one format.
    /// </summary>
    internal sealed record Code(ShaderFileFormat Format, ReadOnlyMemory<byte> Data);
}

/// <summary>
///     What a stage of a <see cref="ShaderFile" /> runs for.
/// </summary>
internal enum ShaderFileStage
{
    Vertex = 0,
    Fragment = 1,
    Compute = 2
}

/// <summary>
///     The format of code in a <see cref="ShaderFile" />, with the same values as SDL's SDL_GPUShaderFormat.
/// </summary>
internal enum ShaderFileFormat
{
    Spirv = 1 << 1,
    Dxil = 1 << 3,
    Msl = 1 << 4
}

/// <summary>
///     How many of each resource a stage of a <see cref="ShaderFile" /> uses, and a compute shader's thread counts. Only compute shaders
///     have writable storage.
/// </summary>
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
