// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public static class GpuModelExtensions
{
    public static Result<GpuModel> LoadModel(this GpuDevice device, string path)
    {
        return LoadModelAsJob(device, path).TakeResult();
    }

    public static LoadJob<GpuModel> LoadModelAsJob(this GpuDevice device, string path)
    {
        return GpuModelLoader.LoadAsJob(device, path);
    }

    public static void BindModel(this GpuRenderPass renderPass, GpuModel model)
    {
        if (GpuModelStore.TryGet(model, "GpuRenderPass.BindModel", out var data))
        {
            renderPass.BindVertexBuffer(data.VertexBuffer);
            renderPass.BindIndexBuffer(data.IndexBuffer, 0, sizeof(uint));
        }
    }

    public static void BindModelPose(
        this GpuRenderPass renderPass,
        GpuModelPose pose,
        int slotIndex = 0)
    {
        if (GpuModelStore.TryGetPose(pose, "GpuRenderPass.BindModelPose", out var data, out var model) &&
            data.TryGetJointBuffer(model, "GpuRenderPass.BindModelPose", out var buffer))
        {
            renderPass.BindVertexStorageBuffer(buffer, slotIndex);
        }
    }

    public static void BindModelMorphTargets(
        this GpuRenderPass renderPass,
        GpuModelPose pose,
        int slotIndex = 1)
    {
        if (GpuModelStore.TryGetPose(pose, "GpuRenderPass.BindModelMorphTargets", out var data, out var model) &&
            data.TryGetMorphBuffer(model, "GpuRenderPass.BindModelMorphTargets", out var buffer))
        {
            renderPass.BindVertexStorageBuffer(buffer, slotIndex);
        }
    }

    public static void BindModelTexture(
        this GpuRenderPass renderPass,
        GpuModelTexture texture,
        int slotIndex = 0)
    {
        renderPass.BindFragmentSampler(texture.Texture, texture.Sampler, slotIndex);
    }

    public static void DrawModelPart(
        this GpuRenderPass renderPass,
        in GpuModelPart part,
        int instanceCount = 1)
    {
        renderPass.DrawPrimitivesIndexed(part.IndexCount, instanceCount, part.FirstIndex, 0, 0);
    }

    public static void DrawModelPart(
        this GpuRenderPass renderPass,
        GpuModelLevelOfDetail levelOfDetail,
        int instanceCount = 1)
    {
        renderPass.DrawPrimitivesIndexed(levelOfDetail.IndexCount, instanceCount, levelOfDetail.FirstIndex, 0, 0);
    }
}
