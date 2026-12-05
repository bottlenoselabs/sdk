// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     An animation of a <see cref="GpuModel" />, such as Walk. Use it by its name, with <see cref="GpuModelPose.TrySetAnimation" />.
/// </summary>
[PublicAPI]
public sealed class GpuModelAnimation
{
    internal GpuModelAnimation(
        string name,
        TimeSpan duration,
        ImmutableArray<GltfChannel> channels)
    {
        Name = name;
        Duration = duration;
        Channels = channels;
    }

    /// <summary>
    ///     Gets the animation's name, such as in Blender.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets how long the animation takes: the time of its last keyframe.
    /// </summary>
    public TimeSpan Duration { get; }

    internal ImmutableArray<GltfChannel> Channels { get; }
}
