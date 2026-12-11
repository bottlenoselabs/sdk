// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

internal static class GltfModelExtensions
{
    private static readonly ConditionalWeakTable<GltfModel, GpuModelVertex[]> VerticesByModel = [];
    private static readonly ConditionalWeakTable<GltfModel, uint[]> IndicesByModel = [];

    extension(GltfModel model)
    {
        public GpuModelVertex[] Vertices => VerticesByModel.GetValue(model, key => [.. key.VertexArrays.SelectMany(array => array)]);

        public uint[] Indices => IndicesByModel.GetValue(model, key => [.. key.IndexArrays.SelectMany(array => array)]);

        public GltfPose CreatePose()
        {
            return new GltfPose(GltfRig.Create(model));
        }
    }

    extension(GltfPose pose)
    {
        public bool TryBlend(
            string name,
            TimeSpan time,
            float weight,
            bool isLooping)
        {
            var animation = pose.Rig.FindAnimation(name);
            if (animation < 0)
            {
                return false;
            }

            pose.Blend(animation, time, weight, isLooping);
            return true;
        }

        public bool TrySetMorphTarget(string name, float weight)
        {
            var morphTarget = pose.Rig.FindMorphTarget(name);
            if (morphTarget < 0)
            {
                return false;
            }

            pose.SetMorphTarget(morphTarget, weight);
            return true;
        }
    }
}
