// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     The parameter of <c>ComputeMain</c> that is given the number of the thread, from 0: a <see cref="uint" />. Usually it's the index of
///     the item to work on. A <see cref="UInt2" /> has the column and row of the thread, such as for a thread for each pixel.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class ThreadIdAttribute : Attribute;
