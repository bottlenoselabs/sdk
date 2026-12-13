// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Diagnostics;

[PublicAPI]
public static partial class Checks
{
    public const string IsEnabledSwitch = "bottlenoselabs.Sdk.Game.Dna.Framework.IsEnabledChecks";

    private static readonly bool IsEnabledValue = !AppContext.TryGetSwitch(IsEnabledSwitch, out var isEnabled) || isEnabled;

    [FeatureSwitchDefinition(IsEnabledSwitch)]
    public static bool IsEnabled => IsEnabledValue;

    internal static ILogger Logger { get; set; } = NullLogger.Instance;

    public static void Fail(string message)
    {
        Fail(Logger, message);
    }

    internal static void Fail(ILogger logger, string message)
    {
        LogCheckFailed(logger, message);
        if (Debugger.IsAttached)
        {
            Debugger.Break();
        }
    }

    [LoggerMessage(LogEventId.CheckFailed, LogLevel.Error, "{Message}")]
    private static partial void LogCheckFailed(ILogger logger, string message);
}
