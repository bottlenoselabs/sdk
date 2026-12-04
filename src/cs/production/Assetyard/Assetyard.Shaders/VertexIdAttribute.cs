// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     The parameter of <c>VertexMain</c> that is given the number of the vertex: a <see cref="uint" />.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class VertexIdAttribute : Attribute;
