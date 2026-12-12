// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[AttributeUsage(AttributeTargets.Struct, Inherited = false)]
public sealed class DontFragmentAttribute : Attribute;

[PublicAPI]
[AttributeUsage(AttributeTargets.Struct, Inherited = false)]
public sealed class SingletonAttribute : Attribute;

[PublicAPI]
[AttributeUsage(AttributeTargets.Struct, Inherited = false)]
public sealed class RelationshipAttribute : Attribute
{
    public bool IsExclusive { get; init; }

    public bool IsDestroyedWithTarget { get; init; }
}

[PublicAPI]
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = true, Inherited = false)]
public sealed class WithAttribute<T> : Attribute
    where T : unmanaged;

[PublicAPI]
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = true, Inherited = false)]
public sealed class WithoutAttribute<T> : Attribute
    where T : unmanaged;

[PublicAPI]
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = true, Inherited = false)]
public sealed class ChangedAttribute<T> : Attribute
    where T : unmanaged;
