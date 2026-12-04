// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     Something in a shader that can't be translated. Only inside <see cref="ShaderTranslator" />, which goes on with the next function.
/// </summary>
#pragma warning disable CA1032, CA1064 // It never leaves ShaderTranslator, and always has a location
internal sealed class ShaderException(
    DiagnosticDescriptor descriptor,
    Location location,
    string message) : Exception(message)
{
    public DiagnosticDescriptor Descriptor { get; } = descriptor;

    public Location Location { get; } = location;
}
#pragma warning restore CA1032, CA1064
