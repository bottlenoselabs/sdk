// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     The diagnostics for shaders in C#: errors for what can't be cooked, and warnings for what's hard to read.
/// </summary>
internal static class Diagnostics
{
    private const string Category = "bottlenoselabs.Assetyard.Shaders";
    private const string HelpLink = "https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/Assetyard/Assetyard.Shaders/README.md#errors-and-warnings";

    public static readonly DiagnosticDescriptor CannotTranslate = new(
        "BLSHADER0001",
        "The shader can't be cooked",
        "{0}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLink,
        // It can't be turned off: Assetyard couldn't cook the shader
        customTags: WellKnownDiagnosticTags.NotConfigurable);

    public static readonly DiagnosticDescriptor TooManyCalculations = new(
        "BLSHADER0101",
        "Too many calculations in one statement",
        "This does {0} calculations, and {1} is the most that's easy to read: give the steps names",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLink);

    public static readonly DiagnosticDescriptor CalculationInConditional = new(
        "BLSHADER0102",
        "A calculation in a result of ? :",
        "This calculates in a result of ? : instead of only choosing: use if, or give both results names first",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLink);

    public static readonly DiagnosticDescriptor MainFunctionNotPublic = new(
        "BLSHADER0103",
        "A main function that isn't public",
        "{0} isn't public, so a test can't call it",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLink);

    public static readonly ImmutableArray<DiagnosticDescriptor> All =
        [CannotTranslate, TooManyCalculations, CalculationInConditional, MainFunctionNotPublic];
}
