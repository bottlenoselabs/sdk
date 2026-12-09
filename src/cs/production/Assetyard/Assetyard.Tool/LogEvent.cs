// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json.Serialization;

namespace bottlenoselabs.Assetyard;

internal sealed record LogEvent(
    string Type,
    string? Path = null,
    string? Asset = null,
    string? Message = null,
    bool IsError = false);

internal sealed record CookRequest(string? Path);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(LogEvent))]
[JsonSerializable(typeof(CookRequest))]
internal sealed partial class LogJsonContext : JsonSerializerContext;
