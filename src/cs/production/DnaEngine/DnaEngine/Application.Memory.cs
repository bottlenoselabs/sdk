// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Text;
using System.Text.Json;

namespace bottlenoselabs.DnaEngine;

public abstract partial class Application
{
    private static readonly JsonWriterOptions IndentedJson = new() { Indented = true };

    private Command CreateMemoryCommand()
    {
        return new Command("memory", "The game's memory as JSON: the hardware, each budget, and each allocator with what it lends and where from", WriteMemory)
        {
            IsDeveloper = true
        };
    }

    private Command CreateMemoryTraceCommand()
    {
        return new Command("memory-trace", "Writes the latest allocations, frees and resets of each thread to a JSON file", WriteMemoryTrace)
        {
            IsDeveloper = true,
            Parameters = [new CommandParameter("path", "string")]
        };
    }

    private CommandResult WriteMemory(ReadOnlySpan<string> arguments)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, IndentedJson))
        {
            Memory.WriteJson(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private CommandResult WriteMemoryTrace(ReadOnlySpan<string> arguments)
    {
        var path = Path.GetFullPath(arguments[0]);
        try
        {
            using var stream = File.Create(path);
            using var writer = new Utf8JsonWriter(stream, IndentedJson);
            Memory.WriteTrace(writer);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Error(ErrorCode.FileUnwritable, $"The memory trace couldn't be written to {path}: {e.Message}");
        }

        return $"The memory trace is in {path}";
    }
}
