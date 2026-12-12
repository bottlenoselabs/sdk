// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public readonly struct GpuModelPose : IEquatable<GpuModelPose>
{
    internal GpuModelPose(int index, int version)
    {
        Index = index;
        Version = version;
    }

    public int Index { get; }

    public int Version { get; }

    public bool IsValid => Version > 0;

    public bool IsCreated => GpuModelStore.TryGetPose(this, out var data) && GpuModelStore.TryGet(data.Model, out _);

    public GpuModel Model => GpuModelStore.TryGetPose(this, "GpuModelPose.Model", out var data, out _) ? data.Model : default;

    public static bool operator ==(GpuModelPose left, GpuModelPose right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(GpuModelPose left, GpuModelPose right)
    {
        return !left.Equals(right);
    }

    public void Reset()
    {
        if (GpuModelStore.TryGetPose(this, "GpuModelPose.Reset", out var data, out var model))
        {
            data.Update(model).Reset();
        }
    }

    public void SetAnimation(
        GpuModelAnimation animation,
        TimeSpan time,
        bool isLooping = true)
    {
        Blend("GpuModelPose.SetAnimation", animation, time, 1, isLooping);
    }

    public void BlendAnimation(
        GpuModelAnimation animation,
        TimeSpan time,
        float weight,
        bool isLooping = true)
    {
        Blend("GpuModelPose.BlendAnimation", animation, time, weight, isLooping);
    }

    public void SetMorphTarget(int morphTarget, float weight)
    {
        if (!GpuModelStore.TryGetPose(this, "GpuModelPose.SetMorphTarget", out var data, out var model))
        {
            return;
        }

        if ((uint)morphTarget >= (uint)model.Rig.MorphTargets.Length || !float.IsFinite(weight))
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"GpuModelPose.SetMorphTarget takes one of the model's morph targets, from 0 to {model.Rig.MorphTargets.Length - 1}, and a finite weight, not {morphTarget} and {weight}.");
            }

            return;
        }

        data.Update(model).SetMorphTarget(morphTarget, weight);
    }

    public void GetPartBounds(
        int partIndex,
        out Vector3 boundsMin,
        out Vector3 boundsMax)
    {
        boundsMin = default;
        boundsMax = default;
        if (!GpuModelStore.TryGetPose(this, "GpuModelPose.GetPartBounds", out var data, out var model))
        {
            return;
        }

        if ((uint)partIndex >= (uint)model.Rig.Parts.Length)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"GpuModelPose.GetPartBounds takes one of the model's parts, from 0 to {model.Rig.Parts.Length - 1}, not {partIndex}.");
            }

            return;
        }

        var bounds = data.Update(model).GetPartBounds(partIndex);
        boundsMin = bounds.Min;
        boundsMax = bounds.Max;
    }

    public Result Upload(GpuCommandBuffer commandBuffer)
    {
        if (!GpuModelStore.TryGetPose(this, "GpuModelPose.Upload", out var data, out var model))
        {
            return new Error(ErrorCode.Disposed, "The pose was destroyed, or its model was unloaded.");
        }

        return data.Upload(commandBuffer, model);
    }

    public void Destroy()
    {
        GpuModelStore.RemovePose(this);
    }

    public bool Equals(GpuModelPose other)
    {
        return Index == other.Index && Version == other.Version;
    }

    public override bool Equals(object? obj)
    {
        return obj is GpuModelPose other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Index, Version);
    }

    public override string ToString()
    {
        return IsValid ? string.Create(CultureInfo.InvariantCulture, $"Pose {Index} v{Version}") : "No pose";
    }

    private void Blend(
        string member,
        GpuModelAnimation animation,
        TimeSpan time,
        float weight,
        bool isLooping)
    {
        if (!GpuModelStore.TryGetPose(this, member, out var data, out var model))
        {
            return;
        }

        if (animation.Model != data.Model || (uint)animation.Index >= (uint)model.Rig.Animations.Length)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"{member} takes one of the animations of the pose's model, {data.Model}, not one of {animation.Model}'s.");
            }

            return;
        }

        data.Update(model).Blend(animation.Index, time, weight, isLooping);
    }
}
