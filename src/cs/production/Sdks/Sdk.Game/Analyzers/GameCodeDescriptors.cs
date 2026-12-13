// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Analyzers;

internal static class GameCodeDescriptors
{
    private const string Category = "bottlenoselabs.Sdk.Game";
    private const string HelpLink = "https://github.com/bottlenoselabs/sdk/blob/main/docs/reference.md#game-code-rules";

    public static DiagnosticDescriptor Create(
        string id,
        string title,
        string message)
    {
        return new DiagnosticDescriptor(id, title, message, Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: HelpLink);
    }
}
