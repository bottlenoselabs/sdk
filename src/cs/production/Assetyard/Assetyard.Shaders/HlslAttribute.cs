// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     What a function is called in HLSL. Assetyard reads it.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class HlslAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
