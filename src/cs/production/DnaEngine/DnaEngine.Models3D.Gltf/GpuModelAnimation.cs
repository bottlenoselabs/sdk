// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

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

    public string Name { get; }

    public TimeSpan Duration { get; }

    internal ImmutableArray<GltfChannel> Channels { get; }
}
