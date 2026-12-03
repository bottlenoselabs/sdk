// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Reflection;

namespace bottlenoselabs.SDL;

/// <summary>
///     Whether the application is a Debug build. Not <c>#if DEBUG</c>, which would be about this library: its package is always a Release build.
/// </summary>
internal static class DebugBuild
{
    public static bool IsDebug { get; } =
        Assembly.GetEntryAssembly()?.GetCustomAttribute<DebuggableAttribute>() is { IsJITOptimizerDisabled: true };
}
