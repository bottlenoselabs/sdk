// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     The field of what <c>VertexMain</c> returns that has the position on the screen: a <see cref="System.Numerics.Vector4" />.
/// </summary>
/// <remarks>
///     <c>FragmentMain</c> gets something else in it: X and Y are the pixel's center in pixels, from the top left, and Z is its depth.
/// </remarks>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class PositionAttribute : Attribute;
