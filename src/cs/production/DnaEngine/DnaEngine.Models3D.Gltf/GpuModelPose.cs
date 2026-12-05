// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     How one character or object that uses a <see cref="GpuModel" /> stands at a moment, such as halfway through a step or a smile. Create one for
///     each with <see cref="GpuModel.CreatePose" />; they share the model.
/// </summary>
/// <remarks>
///     <para>
///         Each frame, set the pose with <see cref="TrySetAnimation" />, copy it to the GPU with <see cref="TryUpload" /> before the render
///         pass, and bind it with <see cref="GpuModelExtensions.BindModelPose" /> before drawing the model's parts.
///     </para>
/// </remarks>
[PublicAPI]
public sealed class GpuModelPose : Disposable
{
    private GltfModel _source;
    private GltfPose _pose;
    private GltfModel? _uploadedSource;
    private GpuDataBuffer? _jointBuffer;
    private GpuDataBuffer? _morphBuffer;
    private GpuTransferBuffer? _transferBuffer;

    internal GpuModelPose(GpuModel model)
    {
        Model = model;
        _source = model.Source;
        _pose = new GltfPose(_source);
    }

    /// <summary>
    ///     Gets the model.
    /// </summary>
    public GpuModel Model { get; }

    /// <summary>
    ///     Puts everything where it is when it isn't animated.
    /// </summary>
    public void Reset()
    {
        Update();
        _pose.Reset();
    }

    /// <summary>
    ///     Attempts to set the pose to a moment of an animation. What the animation doesn't move is at rest.
    /// </summary>
    /// <param name="name">The animation's name. <see cref="GpuModel.Animations" /> has them.</param>
    /// <param name="time">The time since the animation's start.</param>
    /// <param name="isLooping">
    ///     If <c>true</c>, the animation starts again when it ends; otherwise, it stays at its last keyframe.
    /// </param>
    /// <returns><c>true</c> if the model has the animation; otherwise, <c>false</c>, and the pose stays as it was.</returns>
    public bool TrySetAnimation(
        string name,
        TimeSpan time,
        bool isLooping = true)
    {
        return TryBlendAnimation(name, time, 1, isLooping);
    }

    /// <summary>
    ///     Attempts to move the pose toward a moment of an animation, such as to go from walking to running: set one, then blend the other
    ///     with a weight that grows from 0 to 1.
    /// </summary>
    /// <param name="name">The animation's name. <see cref="GpuModel.Animations" /> has them.</param>
    /// <param name="time">The time since the animation's start.</param>
    /// <param name="weight">How far to move toward the animation: from 0, not at all, to 1, all the way.</param>
    /// <param name="isLooping">
    ///     If <c>true</c>, the animation starts again when it ends; otherwise, it stays at its last keyframe.
    /// </param>
    /// <returns><c>true</c> if the model has the animation; otherwise, <c>false</c>, and the pose stays as it was.</returns>
    public bool TryBlendAnimation(
        string name,
        TimeSpan time,
        float weight,
        bool isLooping = true)
    {
        ArgumentNullException.ThrowIfNull(name);
        Update();
        return _pose.TryBlend(name, time, weight, isLooping);
    }

    /// <summary>
    ///     Attempts to set how much of a morph target (Blender's shape keys) the model has, such as to make a character smile whatever else
    ///     it does. Call it after <see cref="TrySetAnimation" />, which sets all of them.
    /// </summary>
    /// <param name="name">The morph target's name. <see cref="GpuModel.MorphTargets" /> has them. All objects that have it change.</param>
    /// <param name="weight">How much of it: usually from 0, nothing, to 1, all of it.</param>
    /// <returns><c>true</c> if the model has the morph target; otherwise, <c>false</c>, and the pose stays as it was.</returns>
    public bool TrySetMorphTarget(string name, float weight)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!float.IsFinite(weight))
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "A weight is a finite number");
        }

        Update();
        return _pose.TrySetMorphTarget(name, weight);
    }

    /// <summary>
    ///     Attempts to copy the pose to the GPU. Call it each frame, before the render pass that draws it begins.
    /// </summary>
    /// <param name="commandBuffer">The command buffer that the pose is drawn with.</param>
    /// <returns><c>true</c> if the pose can be drawn; otherwise, <c>false</c>, and the reason is logged.</returns>
    public bool TryUpload(GpuCommandBuffer commandBuffer)
    {
        ArgumentNullException.ThrowIfNull(commandBuffer);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        Update();

        // Not Marshal.SizeOf, which makes garbage with NativeAOT
        var jointSize = checked(_source.Joints.Length * Unsafe.SizeOf<GpuModelJoint>());
        var morphSize = checked(_source.MorphOffsetCount * Unsafe.SizeOf<GpuModelMorphOffset>());
        if (_jointBuffer == null || _morphBuffer == null || _transferBuffer == null)
        {
            DisposeBuffers();
            if (!Model.Device.TryCreateDataBuffer<GpuModelJoint>(
                    _source.Joints.Length, out _jointBuffer, Path.GetFileName(Model.AssetPath), GpuDataBufferUsages.GraphicsStorageRead) ||
                !Model.Device.TryCreateDataBuffer<GpuModelMorphOffset>(
                    _source.MorphOffsetCount, out _morphBuffer, Path.GetFileName(Model.AssetPath), GpuDataBufferUsages.GraphicsStorageRead) ||
                !Model.Device.TryCreateUploadTransferBuffer(checked(jointSize + morphSize), out _transferBuffer))
            {
                return false;
            }
        }

        // Cycled: the GPU can still be drawing the previous frame with what the buffers had
        var destination = _transferBuffer.MapAsSpan(true);
        if (destination.IsEmpty)
        {
            return false;
        }

        _pose.GetJoints(MemoryMarshal.Cast<byte, GpuModelJoint>(destination[..jointSize]));
        _pose.GetMorphOffsets(MemoryMarshal.Cast<byte, GpuModelMorphOffset>(destination.Slice(jointSize, morphSize)));
        _transferBuffer.Unmap();
        using (var copyPass = commandBuffer.BeginCopyPass())
        {
            copyPass.UploadToDataBuffer(_transferBuffer, 0, _jointBuffer, 0, jointSize, true);
            copyPass.UploadToDataBuffer(_transferBuffer, jointSize, _morphBuffer, 0, morphSize, true);
            copyPass.End();
        }

        _uploadedSource = _source;
        return true;
    }

    internal GpuDataBuffer GetJointBuffer()
    {
        return GetUploaded(_jointBuffer);
    }

    internal GpuDataBuffer GetMorphBuffer()
    {
        return GetUploaded(_morphBuffer);
    }

    private GpuDataBuffer GetUploaded(GpuDataBuffer? buffer)
    {
        // After hot reload, the buffer can be too small for the new model
        return buffer != null && _uploadedSource == Model.Source
            ? buffer
            : throw new InvalidOperationException("The pose isn't on the GPU: call TryUpload each frame, before the render pass.");
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // The buffers have finalizers of their own
        if (isDisposing)
        {
            DisposeBuffers();
        }
    }

    // After hot reload, the model can have other bones and parts
    private void Update()
    {
        if (_source == Model.Source)
        {
            return;
        }

        _source = Model.Source;
        _pose = new GltfPose(_source);
        DisposeBuffers();
    }

    private void DisposeBuffers()
    {
        _jointBuffer?.Dispose();
        _morphBuffer?.Dispose();
        _transferBuffer?.Dispose();
        _jointBuffer = null;
        _morphBuffer = null;
        _transferBuffer = null;
    }
}
