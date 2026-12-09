// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

internal sealed record ShaderTranslation(
    string Hlsl,
    IReadOnlyList<(DiagnosticDescriptor Descriptor, Location Location, string Message)> Errors,
    IReadOnlyList<IMethodSymbol> MainFunctions,
    IReadOnlyList<IOperation> Bodies);
