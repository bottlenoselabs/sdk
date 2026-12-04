// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     The parameter of <c>VertexMain</c> that is given the number of the instance, when one draw call draws the same vertices several
///     times: a <see cref="uint" />.
/// </summary>
/// <remarks>
///     <para>Draw with 0 as the first instance: with another one, some GPUs count from there, and others from 0.</para>
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class InstanceIdAttribute : Attribute;
