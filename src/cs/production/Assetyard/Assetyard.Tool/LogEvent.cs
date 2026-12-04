// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json.Serialization;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     One line of <c>watch --json</c>. bottlenoselabs.GameEngine.Editor reads them: change its AssetyardEvent with this.
/// </summary>
/// <param name="Type">What happened: cooking, cooked, unchanged, failed, deleted, ready or message.</param>
/// <param name="Path">The raw file's full path; null for ready and message.</param>
/// <param name="Asset">The raw file's path relative to its Assets folder, with forward slashes; null for ready and message.</param>
/// <param name="Message">Why it failed, the warnings of one that was cooked, or the message.</param>
/// <param name="IsError">Whether it's something that went wrong.</param>
internal sealed record LogEvent(
    string Type,
    string? Path = null,
    string? Asset = null,
    string? Message = null,
    bool IsError = false);

/// <summary>
///     What <c>watch --json</c> takes, one to a line: a raw file to cook again.
/// </summary>
internal sealed record CookRequest(string? Path);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(LogEvent))]
[JsonSerializable(typeof(CookRequest))]
internal sealed partial class LogJsonContext : JsonSerializerContext;
