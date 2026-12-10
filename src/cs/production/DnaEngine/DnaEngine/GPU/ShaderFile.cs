// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed record ShaderFile(IReadOnlyList<ShaderFile.Stage> Stages)
{
    public const string Extension = ".shader";

    public const int Version = 2;

    private const int MaximumStageCount = 3;
    private const int MaximumCodeCount = 32;
    private const int MaximumUniformBufferCount = 16;

    private const string Damaged = "The cooked shader is damaged.";

    private static ReadOnlySpan<byte> Magic => "SHDR"u8;

    public static bool TryRead(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out ShaderFile? file,
        [NotNullWhen(false)] out string? error)
    {
        file = null;
        if (!data.Span.StartsWith(Magic))
        {
            error = "It isn't a cooked shader.";
            return false;
        }

        error = Damaged;
        var reader = new CookedFileReader(data, Magic.Length);
        if (!reader.TryReadInt32(out var version))
        {
            return false;
        }

        if (version != Version)
        {
            error = $"It's a cooked shader of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook it again.";
            return false;
        }

        if (!reader.TryReadCount(MaximumStageCount, out var stageCount))
        {
            return false;
        }

        var stages = new Stage[stageCount];
        for (var i = 0; i < stages.Length; i++)
        {
            if (!TryReadStage(ref reader, out var stage))
            {
                return false;
            }

            stages[i] = stage;
        }

        file = new ShaderFile(stages);
        error = null;
        return true;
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

    private static bool TryReadStage(ref CookedFileReader reader, [NotNullWhen(true)] out Stage? stage)
    {
        stage = null;
        if (!reader.TryReadInt32(out var kind) ||
            !reader.TryReadString(out var entryPoint) ||
            !reader.TryReadUInt32(out var samplers) ||
            !reader.TryReadUInt32(out var storageTextures) ||
            !reader.TryReadUInt32(out var storageBuffers) ||
            !reader.TryReadUInt32(out var writableStorageTextures) ||
            !reader.TryReadUInt32(out var writableStorageBuffers) ||
            !reader.TryReadUInt32(out var uniformBuffers) ||
            !reader.TryReadUInt32(out var threadsX) ||
            !reader.TryReadUInt32(out var threadsY) ||
            !reader.TryReadUInt32(out var threadsZ) ||
            !reader.TryReadCount(MaximumUniformBufferCount, out var uniformSizeCount))
        {
            return false;
        }

        var counts = new ShaderFileCounts
        {
            Samplers = samplers,
            StorageTextures = storageTextures,
            StorageBuffers = storageBuffers,
            WritableStorageTextures = writableStorageTextures,
            WritableStorageBuffers = writableStorageBuffers,
            UniformBuffers = uniformBuffers,
            ThreadsX = threadsX,
            ThreadsY = threadsY,
            ThreadsZ = threadsZ
        };
        var uniformSizes = new int[uniformSizeCount];
        for (var i = 0; i < uniformSizes.Length; i++)
        {
            if (!reader.TryReadInt32(out uniformSizes[i]))
            {
                return false;
            }
        }

        if (!reader.TryReadCount(MaximumCodeCount, out var codeCount))
        {
            return false;
        }

        var codes = new Code[codeCount];
        for (var i = 0; i < codes.Length; i++)
        {
            if (!reader.TryReadInt32(out var format) || !reader.TryReadBytes(out var data))
            {
                return false;
            }

            codes[i] = new Code((ShaderFileFormat)format, data);
        }

        stage = new Stage((ShaderFileStage)kind, entryPoint, counts, uniformSizes, codes);
        return true;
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
