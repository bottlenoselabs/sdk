// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal static class GpuModelStore
{
    private static readonly Lock Gate = new();
    private static readonly HandleTable<GpuModelData> Models = new();
    private static readonly HandleTable<GpuModelPoseData> Poses = new();

    public static GpuModel Add(GpuModelData data)
    {
        lock (Gate)
        {
            var index = Models.Add(out var version);
            Models.GetValue(index) = data;
            var model = new GpuModel(index, version);
            data.Attach(model);
            return model;
        }
    }

    public static bool TryGet(GpuModel model, [NotNullWhen(true)] out GpuModelData? data)
    {
        return Models.TryGet(model.Index, model.Version, out data);
    }

    public static bool TryGet(
        GpuModel model,
        string member,
        [NotNullWhen(true)] out GpuModelData? data)
    {
        if (TryGet(model, out data))
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"{member} is for a loaded model, and {model} isn't: it was unloaded, or it's a default GpuModel.");
        }

        return false;
    }

    public static void Replace(GpuModel model, GpuModelData data)
    {
        GpuModelData? previous;
        lock (Gate)
        {
            if (!TryGet(model, out previous))
            {
                data.Release();
                return;
            }

            Models.GetValue(model.Index) = data;
            data.RestPose = previous.RestPose;
            data.Attach(model);
        }

        previous.Release();
    }

    public static void Remove(GpuModel model)
    {
        GpuModelData? data;
        lock (Gate)
        {
            if (!TryGet(model, "GpuModel.Unload", out data))
            {
                return;
            }

            for (var i = 0; i < Poses.Count; i++)
            {
                if (Poses.IsUsed(i) && Poses.GetValue(i)!.Model == model)
                {
                    Poses.GetValue(i)!.Stop();
                    Poses.Remove(i);
                }
            }

            Models.GetValue(model.Index) = null;
            Models.Remove(model.Index);
        }

        data.Release();
    }

    public static GpuModelPose AddPose(GpuModel model)
    {
        lock (Gate)
        {
            if (!TryGet(model, "GpuModel.CreatePose", out var data))
            {
                return default;
            }

            var index = Poses.Add(out var version);
            ref var pose = ref Poses.GetValue(index);
            if (pose == null)
            {
                pose = new GpuModelPoseData(model, data.Rig);
            }
            else
            {
                pose.Restart(model, data.Rig);
            }

            return new GpuModelPose(index, version);
        }
    }

    public static GpuModelPoseData? GetRestPose(GpuModelData model)
    {
        if (TryGetPose(model.RestPose, out var data))
        {
            return data;
        }

        model.RestPose = AddPose(model.Model);
        return TryGetPose(model.RestPose, out data) ? data : null;
    }

    public static bool TryGetPose(GpuModelPose pose, [NotNullWhen(true)] out GpuModelPoseData? data)
    {
        return Poses.TryGet(pose.Index, pose.Version, out data);
    }

    public static bool TryGetPose(
        GpuModelPose pose,
        string member,
        [NotNullWhen(true)] out GpuModelPoseData? data,
        [NotNullWhen(true)] out GpuModelData? model)
    {
        if (TryGetPose(pose, out data) && TryGet(data.Model, out model))
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"{member} is for a pose that was created and isn't destroyed, and {pose} isn't: it was destroyed, its model was unloaded, or it's a default GpuModelPose.");
        }

        data = null;
        model = null;
        return false;
    }

    public static void RemovePose(GpuModelPose pose)
    {
        lock (Gate)
        {
            if (!TryGetPose(pose, "GpuModelPose.Destroy", out var data, out _))
            {
                return;
            }

            data.Stop();
            Poses.Remove(pose.Index);
        }
    }
}
