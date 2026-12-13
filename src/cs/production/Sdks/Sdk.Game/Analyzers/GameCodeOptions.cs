// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Analyzers;

internal static class GameCodeOptions
{
    public static bool IsEnabled(AnalyzerOptions options)
    {
        return options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.IsEnabledGameCodeRules", out var value) &&
               string.Equals(value, "true", System.StringComparison.OrdinalIgnoreCase);
    }
}
