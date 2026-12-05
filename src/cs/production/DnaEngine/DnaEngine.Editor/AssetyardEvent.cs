// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json.Serialization;

namespace bottlenoselabs.GameEngine.Editor;

// A line that `assetyard watch --json` writes: Assetyard's LogEvent
internal sealed record AssetyardEvent(
    string Type,
    string? Path = null,
    string? Asset = null,
    string? Message = null,
    bool IsError = false);

// A line that it reads: a raw file to cook again
internal sealed record CookRequest(string Path);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AssetyardEvent))]
[JsonSerializable(typeof(CookRequest))]
internal sealed partial class AssetyardJsonContext : JsonSerializerContext;
