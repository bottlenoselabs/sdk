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

    // The shader and its main functions
    public static readonly DiagnosticDescriptor ShaderClass = CreateError("BLSHADER0001", "The file doesn't have one shader");
    public static readonly DiagnosticDescriptor NoMainFunction = CreateError("BLSHADER0002", "The shader has no main function");
    public static readonly DiagnosticDescriptor DuplicateMainFunction = CreateError("BLSHADER0003", "The shader has a main function twice");
    public static readonly DiagnosticDescriptor MainFunctionParameters = CreateError("BLSHADER0004", "A main function has the wrong parameters");
    public static readonly DiagnosticDescriptor MainFunctionReturnType = CreateError("BLSHADER0005", "A main function returns the wrong type");
    public static readonly DiagnosticDescriptor StageField = CreateError("BLSHADER0006", "A field can't go from one stage to the next");
    public static readonly DiagnosticDescriptor ComputeWithOtherStages = CreateError("BLSHADER0007", "A compute shader has other stages");
    public static readonly DiagnosticDescriptor ThreadsPerGroup = CreateError("BLSHADER0008", "ComputeMain doesn't say how many threads are in a group");

    // Uniforms
    public static readonly DiagnosticDescriptor UniformParameter = CreateError("BLSHADER0011", "A parameter doesn't say whose uniforms it has");
    public static readonly DiagnosticDescriptor UniformType = CreateError("BLSHADER0012", "A type can't be in uniforms");
    public static readonly DiagnosticDescriptor UniformLayout = CreateError("BLSHADER0013", "A uniform goes across 16 bytes");
    public static readonly DiagnosticDescriptor UniformOfOtherStage = CreateError("BLSHADER0014", "A stage uses the uniforms of another one");

    // C# in functions and structs
    public static readonly DiagnosticDescriptor UnsupportedType = CreateError("BLSHADER0021", "A shader can't use this type");
    public static readonly DiagnosticDescriptor UnsupportedCode = CreateError("BLSHADER0022", "A shader can't use this C#");
    public static readonly DiagnosticDescriptor Recursion = CreateError("BLSHADER0023", "A function calls itself");
    public static readonly DiagnosticDescriptor ChangingField = CreateError("BLSHADER0024", "A shader uses a field that can change");
    public static readonly DiagnosticDescriptor UnsupportedStruct = CreateError("BLSHADER0025", "A shader can't use this struct");
    public static readonly DiagnosticDescriptor ChangingStruct = CreateError("BLSHADER0026", "A method of a struct changes it");
    public static readonly DiagnosticDescriptor FragmentFunction = CreateError("BLSHADER0027", "A stage uses a function that only the fragment stage has");

    // Textures and storage buffers
    public static readonly DiagnosticDescriptor ResourceOfOtherStage = CreateError("BLSHADER0031", "A stage uses a texture or storage buffer that it can't have");
    public static readonly DiagnosticDescriptor ResourceAsValue = CreateError("BLSHADER0032", "A texture or storage buffer is used as a value");
    public static readonly DiagnosticDescriptor StorageType = CreateError("BLSHADER0033", "A type can't be in a storage buffer");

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
    [
        ShaderClass,
        NoMainFunction,
        DuplicateMainFunction,
        MainFunctionParameters,
        MainFunctionReturnType,
        StageField,
        ComputeWithOtherStages,
        ThreadsPerGroup,
        UniformParameter,
        UniformType,
        UniformLayout,
        UniformOfOtherStage,
        UnsupportedType,
        UnsupportedCode,
        Recursion,
        ChangingField,
        UnsupportedStruct,
        ChangingStruct,
        FragmentFunction,
        ResourceOfOtherStage,
        ResourceAsValue,
        StorageType,
        TooManyCalculations,
        CalculationInConditional,
        MainFunctionNotPublic
    ];

    // It can't be turned off: Assetyard couldn't cook the shader. The message says what's wrong in this one
    private static DiagnosticDescriptor CreateError(string id, string title)
    {
        return new DiagnosticDescriptor(
            id,
            title,
            "{0}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpLink,
            customTags: WellKnownDiagnosticTags.NotConfigurable);
    }
}
