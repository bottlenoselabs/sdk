// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     The field of what <c>FragmentMain</c> returns that has the depth of the pixel: a <see cref="float" /> from 0 to 1. The GPU compares
///     and writes it instead of the depth that the triangle has there.
/// </summary>
/// <remarks>
///     With it, the GPU can't skip hidden pixels before it runs <c>FragmentMain</c>, so only use it when the depth has to be another one.
/// </remarks>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class DepthAttribute : Attribute;
