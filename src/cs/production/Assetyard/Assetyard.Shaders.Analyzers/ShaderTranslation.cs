// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     What <see cref="ShaderTranslator" /> made of a shader.
/// </summary>
/// <param name="Hlsl">The HLSL. Only valid without errors.</param>
/// <param name="Errors">What can't be translated: at most one for each function.</param>
/// <param name="MainFunctions">The functions that are stages.</param>
/// <param name="Bodies">The code of each function that the shader uses, in its own file and in others.</param>
internal sealed record ShaderTranslation(
    string Hlsl,
    IReadOnlyList<(DiagnosticDescriptor Descriptor, Location Location, string Message)> Errors,
    IReadOnlyList<IMethodSymbol> MainFunctions,
    IReadOnlyList<IMethodBodyOperation> Bodies);
