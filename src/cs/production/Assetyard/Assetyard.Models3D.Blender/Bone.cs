// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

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

    public string Name { get; }

    public Vector3 Head { get; }

    public Vector3 Tail { get; }

    public Bone? Parent { get; }

    public SkeletonObject Skeleton { get; }
}
