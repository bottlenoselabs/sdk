// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public static class GpuModelExtensions
{
    public static GpuModel? LoadModel(
        this GpuDevice device,
        string path,
        out string? error)
    {
        return LoadModelAsJob(device, path).TakeResult(out error);
    }

    public static LoadJob<GpuModel> LoadModelAsJob(this GpuDevice device, string path)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(path);
        return GpuModelLoader.LoadAsJob(device, path);
    }

    public static void BindModel(this GpuRenderPass renderPass, GpuModel model)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(model);

        renderPass.BindVertexBuffer(model.VertexBuffer);
        renderPass.BindIndexBuffer(model.IndexBuffer, 0, sizeof(uint));
    }

    public static void BindModelPose(
        this GpuRenderPass renderPass,
        GpuModelPose pose,
        int slotIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(pose);

        renderPass.BindVertexStorageBuffer(pose.GetJointBuffer(), slotIndex);
    }

    public static void BindModelMorphTargets(
        this GpuRenderPass renderPass,
        GpuModelPose pose,
        int slotIndex = 1)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(pose);

        renderPass.BindVertexStorageBuffer(pose.GetMorphBuffer(), slotIndex);
    }

    public static void BindModelTexture(
        this GpuRenderPass renderPass,
        GpuModelTexture texture,
        int slotIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(texture);

        renderPass.BindFragmentSampler(texture.Texture, texture.Sampler, slotIndex);
    }

    public static void DrawModelPart(
        this GpuRenderPass renderPass,
        GpuModelPart part,
        int instanceCount = 1)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(part);

        renderPass.DrawPrimitivesIndexed(part.IndexCount, instanceCount, part.FirstIndex, 0, 0);
    }

    public static void DrawModelPart(
        this GpuRenderPass renderPass,
        GpuModelLevelOfDetail levelOfDetail,
        int instanceCount = 1)
    {
        ArgumentNullException.ThrowIfNull(renderPass);

        renderPass.DrawPrimitivesIndexed(levelOfDetail.IndexCount, instanceCount, levelOfDetail.FirstIndex, 0, 0);
    }
}
