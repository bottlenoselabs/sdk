// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

// Disposing on all paths: the rule doesn't see that a model owns its buffers, and that they're only created when loading succeeds
#pragma warning disable CA2000

/// <summary>
///     Loads and draws 3D models with <see cref="GpuDevice" /> and <see cref="GpuRenderPass" />.
/// </summary>
[PublicAPI]
public static class GpuModelExtensions
{
    /// <summary>
    ///     Attempts to load a 3D model from the cooked assets: a .glb file (binary glTF), such as Assetyard cooks from a .blend file or a
    ///     .model.cs script. With hot reload, the model is reloaded when its asset is cooked again.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Loads triangles, objects, materials, textures, skeletons, morph targets (Blender's shape keys) and animations. A warning is
    ///         logged for a model with something that isn't loaded.
    ///     </para>
    /// </remarks>
    /// <param name="device">The device to load the model to.</param>
    /// <param name="path">The model's path relative to <see cref="Assets.Directory" />, such as <c>Models/Crate.glb</c>.</param>
    /// <param name="model">If successful, the model; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the model was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
    public static bool TryLoadModel(
        this GpuDevice device,
        string path,
        [NotNullWhen(true)] out GpuModel? model)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(path);

        var application = Application.Current;
        if (!GpuModelLoader.TryLoad(device, application.Assets, application.Logger, path, out var resources))
        {
            model = null;
            return false;
        }

        model = new GpuModel(device, application.Assets, application.Logger, path, resources);
        return true;
    }

    /// <summary>
    ///     Binds the vertices and indices of a model, to draw its parts with
    ///     <see cref="DrawModelPart(GpuRenderPass, GpuModelPart, int)" />. The pipeline's vertices are <see cref="GpuModelVertex" />.
    /// </summary>
    /// <param name="renderPass">The render pass.</param>
    /// <param name="model">The model.</param>
    public static void BindModel(this GpuRenderPass renderPass, GpuModel model)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(model);

        renderPass.BindVertexBuffer(model.VertexBuffer);
        renderPass.BindIndexBuffer(model.IndexBuffer, 0, sizeof(uint));
    }

    /// <summary>
    ///     Binds a pose, for the vertex shader to move the vertices of the model's parts with. In HLSL, it's a <c>ByteAddressBuffer</c> in
    ///     <c>space0</c>; the package's readme has the code that reads it.
    /// </summary>
    /// <param name="renderPass">The render pass.</param>
    /// <param name="pose">The pose, copied to the GPU this frame with <see cref="GpuModelPose.TryUpload" />.</param>
    /// <param name="slotIndex">The index of the buffer among the vertex shader's storage buffers.</param>
    /// <exception cref="InvalidOperationException">The pose wasn't copied to the GPU.</exception>
    public static void BindModelPose(
        this GpuRenderPass renderPass,
        GpuModelPose pose,
        int slotIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(pose);

        renderPass.BindVertexStorageBuffer(pose.GetJointBuffer(), slotIndex);
    }

    /// <summary>
    ///     Binds how far a pose's morph targets (Blender's shape keys) move each vertex, for the vertex shader to add. In HLSL, it's a
    ///     <c>ByteAddressBuffer</c> in <c>space0</c>; the package's readme has the code that reads it. Models without morph targets can be
    ///     drawn with the same shader.
    /// </summary>
    /// <param name="renderPass">The render pass.</param>
    /// <param name="pose">The pose, copied to the GPU this frame with <see cref="GpuModelPose.TryUpload" />.</param>
    /// <param name="slotIndex">The index of the buffer among the vertex shader's storage buffers.</param>
    /// <exception cref="InvalidOperationException">The pose wasn't copied to the GPU.</exception>
    public static void BindModelMorphTargets(
        this GpuRenderPass renderPass,
        GpuModelPose pose,
        int slotIndex = 1)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(pose);

        renderPass.BindVertexStorageBuffer(pose.GetMorphBuffer(), slotIndex);
    }

    /// <summary>
    ///     Binds a texture of a part's <see cref="GpuModelPart.Material" />, for the fragment shader to read. In HLSL, it's a
    ///     <c>Texture2D</c> and a <c>SamplerState</c> in <c>space2</c>.
    /// </summary>
    /// <param name="renderPass">The render pass.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="slotIndex">The index of the texture among the fragment shader's textures.</param>
    public static void BindModelTexture(
        this GpuRenderPass renderPass,
        GpuModelTexture texture,
        int slotIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(texture);

        renderPass.BindFragmentSampler(texture.Texture, texture.Sampler, slotIndex);
    }

    /// <summary>
    ///     Draws a part of the model that was bound with <see cref="BindModel" />. The part's transform and material are for the game to
    ///     give to its shaders first.
    /// </summary>
    /// <param name="renderPass">The render pass.</param>
    /// <param name="part">The part.</param>
    /// <param name="instanceCount">The number of instances to draw.</param>
    /// <exception cref="InvalidOperationException">No graphics pipeline is bound.</exception>
    public static void DrawModelPart(
        this GpuRenderPass renderPass,
        GpuModelPart part,
        int instanceCount = 1)
    {
        ArgumentNullException.ThrowIfNull(renderPass);
        ArgumentNullException.ThrowIfNull(part);

        renderPass.DrawPrimitivesIndexed(part.IndexCount, instanceCount, part.FirstIndex, 0, 0);
    }

    /// <summary>
    ///     Draws a level of detail of a part of the model that was bound with <see cref="BindModel" />, such as one that
    ///     <see cref="GpuModelPart.GetLevelOfDetail(Matrix4x4, Vector3, float, float)" /> chose. The part's transform and material are for
    ///     the game to give to its shaders first, as for the part itself.
    /// </summary>
    /// <param name="renderPass">The render pass.</param>
    /// <param name="levelOfDetail">The level of detail.</param>
    /// <param name="instanceCount">The number of instances to draw.</param>
    /// <exception cref="InvalidOperationException">No graphics pipeline is bound.</exception>
    public static void DrawModelPart(
        this GpuRenderPass renderPass,
        GpuModelLevelOfDetail levelOfDetail,
        int instanceCount = 1)
    {
        ArgumentNullException.ThrowIfNull(renderPass);

        renderPass.DrawPrimitivesIndexed(levelOfDetail.IndexCount, instanceCount, levelOfDetail.FirstIndex, 0, 0);
    }
}
