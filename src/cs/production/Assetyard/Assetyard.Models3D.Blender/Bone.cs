// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     A bone of a <see cref="SkeletonObject" />.
/// </summary>
public sealed class Bone
{
    internal Bone(
        SkeletonObject skeleton,
        string name,
        Vector3 head,
        Vector3 tail,
        Bone? parent)
    {
        Skeleton = skeleton;
        Name = name;
        Head = head;
        Tail = tail;
        Parent = parent;
    }

    /// <summary>
    ///     Gets the bone's name, unique in its skeleton.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets where the bone starts, and turns around, relative to the skeleton.
    /// </summary>
    public Vector3 Head { get; }

    /// <summary>
    ///     Gets where the bone ends, relative to the skeleton.
    /// </summary>
    public Vector3 Tail { get; }

    /// <summary>
    ///     Gets the bone that this one moves with.
    /// </summary>
    public Bone? Parent { get; }

    /// <summary>
    ///     Gets the skeleton that has the bone.
    /// </summary>
    public SkeletonObject Skeleton { get; }
}
