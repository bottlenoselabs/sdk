// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public readonly record struct GpuModelAnimation
{
    internal GpuModelAnimation(
        GpuModel model,
        int index,
        TimeSpan duration)
    {
        Model = model;
        Index = index;
        Duration = duration;
    }

    public GpuModel Model { get; }

    public int Index { get; }

    public TimeSpan Duration { get; }

    public string Name => GpuModelStore.TryGet(Model, out var data) && (uint)Index < (uint)data.Rig.AnimationNames.Length
        ? data.Rig.AnimationNames[Index]
        : string.Empty;
}
