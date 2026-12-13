// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Diagnostics;

[PublicAPI]
[AttributeUsage(AttributeTargets.Struct | AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
public sealed class AllowCopyAttribute : Attribute
{
    public AllowCopyAttribute()
    {
    }

    public AllowCopyAttribute(Type type)
    {
        Type = type;
    }

    public Type? Type { get; }
}
