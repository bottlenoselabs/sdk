// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     The parameter of a shader's constructor with what the game pushes for <c>ComputeMain</c>. The first one is slot 0, the next one slot 1.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class ComputeUniformsAttribute : Attribute;
