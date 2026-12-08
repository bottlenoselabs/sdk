// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Reads and writes binary glTF (.glb): its JSON, and its binary chunk, the bytes of buffer 0.
/// </summary>
internal static class Glb
{
    // "glTF" and the version. Then each chunk: its length, its type ("JSON" or "BIN") and its bytes
    private const uint Magic = 0x46546C67;
    private const uint Version = 2;
    private const uint JsonChunkType = 0x4E4F534A;
    private const uint BinaryChunkType = 0x004E4942;
    private const int HeaderLength = 12;
    private const int ChunkHeaderLength = 8;

    /// <summary>
    ///     Reads a model's JSON, and its binary chunk, which a model without vertices or images doesn't have.
    /// </summary>
    /// <exception cref="FormatException">It isn't binary glTF 2.0.</exception>
    /// <exception cref="JsonException">Its JSON can't be read.</exception>
    public static (JsonObject Root, byte[] Binary) Read(byte[] glb)
    {
        if (glb.Length < HeaderLength + ChunkHeaderLength ||
            BinaryPrimitives.ReadUInt32LittleEndian(glb) != Magic ||
            BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(4)) != Version ||
            BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(HeaderLength + 4)) != JsonChunkType)
        {
            throw new FormatException("it isn't binary glTF 2.0");
        }

        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(HeaderLength));
        if (jsonLength < 0 || jsonLength > glb.Length - HeaderLength - ChunkHeaderLength)
        {
            throw new FormatException("its JSON chunk is longer than the file");
        }

        var json = glb.AsSpan(HeaderLength + ChunkHeaderLength, jsonLength);
        if (JsonNode.Parse(json) is not JsonObject root)
        {
            throw new FormatException("its JSON isn't an object");
        }

        var binaryStart = HeaderLength + ChunkHeaderLength + jsonLength;
        if (glb.Length < binaryStart + ChunkHeaderLength ||
            BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(binaryStart + 4)) != BinaryChunkType)
        {
            return (root, []);
        }

        var binaryLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(binaryStart));
        if (binaryLength < 0 || binaryLength > glb.Length - binaryStart - ChunkHeaderLength)
        {
            throw new FormatException("its binary chunk is longer than the file");
        }

        return (root, glb.AsSpan(binaryStart + ChunkHeaderLength, binaryLength).ToArray());
    }

    /// <summary>
    ///     Writes a model: its JSON, and its binary chunk, padded as glTF needs.
    /// </summary>
    public static byte[] Write(JsonObject root, byte[] binary)
    {
        using var jsonStream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(jsonStream))
        {
            root.WriteTo(writer);
        }

        var json = jsonStream.ToArray();
        var jsonLength = PadToFour(json.Length);
        var binaryLength = PadToFour(binary.Length);
        var binaryStart = HeaderLength + ChunkHeaderLength + jsonLength;
        var glb = new byte[binaryStart + ChunkHeaderLength + binaryLength];
        BinaryPrimitives.WriteUInt32LittleEndian(glb, Magic);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(4), Version);
        BinaryPrimitives.WriteInt32LittleEndian(glb.AsSpan(8), glb.Length);
        WriteChunk(glb.AsSpan(HeaderLength), JsonChunkType, json, jsonLength, (byte)' ');
        WriteChunk(glb.AsSpan(binaryStart), BinaryChunkType, binary, binaryLength, 0);
        return glb;
    }

    /// <summary>
    ///     Gets the bytes of a buffer view in buffer 0.
    /// </summary>
    /// <exception cref="FormatException">The view isn't inside the binary chunk.</exception>
    public static ReadOnlySpan<byte> GetBytes(byte[] binary, JsonNode view)
    {
        var offset = view["byteOffset"]?.GetValue<int>() ?? 0;
        var length = view["byteLength"]?.GetValue<int>() ?? 0;
        if (offset < 0 || length < 0 || offset > binary.Length - length)
        {
            throw new FormatException("a buffer view isn't inside the binary chunk");
        }

        return binary.AsSpan(offset, length);
    }

    /// <summary>
    ///     Adds an extension to the model's extensionsUsed, and to its extensionsRequired when it can't be read without it.
    /// </summary>
    public static void AddExtension(
        JsonObject root,
        string extension,
        bool isRequired)
    {
        string[] lists = isRequired ? ["extensionsUsed", "extensionsRequired"] : ["extensionsUsed"];
        foreach (var name in lists)
        {
            if (root[name] is not JsonArray list)
            {
                list = [];
                root[name] = list;
            }

            if (!list.Any(item => item?.GetValue<string>() == extension))
            {
                list.Add(extension);
            }
        }
    }

    /// <summary>
    ///     Gets whether the model uses an extension.
    /// </summary>
    public static bool UsesExtension(JsonObject root, string extension)
    {
        return root["extensionsUsed"] is JsonArray list && list.Any(item => item?.GetValue<string>() == extension);
    }

    /// <summary>
    ///     Gets whether the model's bytes are all in its binary chunk: one buffer, without a URI.
    /// </summary>
    public static bool IsOneBuffer(JsonObject root)
    {
        return root["buffers"] is JsonArray { Count: 1 } buffers && buffers[0]?["uri"] == null;
    }

    /// <summary>
    ///     Rounds a length up to a multiple of 4: chunks, and vertices in buffer views, start at one.
    /// </summary>
    public static int PadToFour(int length)
    {
        return (length + 3) / 4 * 4;
    }

    // glTF pads the JSON with spaces, and the binary chunk with zeros
    private static void WriteChunk(
        Span<byte> destination,
        uint type,
        ReadOnlySpan<byte> content,
        int length,
        byte padding)
    {
        BinaryPrimitives.WriteInt32LittleEndian(destination, length);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[4..], type);
        content.CopyTo(destination[ChunkHeaderLength..]);
        destination.Slice(ChunkHeaderLength + content.Length, length - content.Length).Fill(padding);
    }
}
