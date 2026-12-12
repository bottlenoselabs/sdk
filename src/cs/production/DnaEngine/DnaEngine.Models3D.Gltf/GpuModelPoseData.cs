// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class GpuModelPoseData
{
    private GltfRig? _uploadedRig;
    private GpuDataBuffer? _jointBuffer;
    private GpuDataBuffer? _morphBuffer;
    private GpuTransferBuffer? _transferBuffer;
    private GltfBounds[] _partBounds = [];

    public GpuModelPoseData(GpuModel model, GltfRig rig)
    {
        Model = model;
        Pose = new GltfPose(rig);
    }

    public GpuModel Model { get; private set; }

    public GltfPose Pose { get; }

    public ReadOnlySpan<GltfBounds> PartBounds => _partBounds;

    public void Restart(GpuModel model, GltfRig rig)
    {
        Model = model;
        Pose.SetRig(rig);
    }

    public void Stop()
    {
        DisposeBuffers();
        Model = default;
    }

    public GltfPose Update(GpuModelData model)
    {
        if (Pose.Rig != model.Rig)
        {
            Pose.SetRig(model.Rig);
            DisposeBuffers();
        }

        return Pose;
    }

    public Result Upload(GpuCommandBuffer commandBuffer, GpuModelData model)
    {
        var pose = Update(model);
        var rig = model.Rig;
        var jointSize = checked(rig.Joints.Length * Unsafe.SizeOf<GpuModelJoint>());
        var morphSize = checked(rig.MorphOffsetCount * Unsafe.SizeOf<GpuModelMorphOffset>());
        if (_jointBuffer == null || _morphBuffer == null || _transferBuffer == null)
        {
            DisposeBuffers();
            var name = Path.GetFileName(model.AssetPath);
            var jointBufferResult = model.Device.CreateDataBuffer<GpuModelJoint>(rig.Joints.Length, name, GpuDataBufferUsages.GraphicsStorageRead);
            if (!jointBufferResult.TryGetValue(out _jointBuffer))
            {
                return jointBufferResult.Error;
            }

            var morphBufferResult = model.Device.CreateDataBuffer<GpuModelMorphOffset>(rig.MorphOffsetCount, name, GpuDataBufferUsages.GraphicsStorageRead);
            if (!morphBufferResult.TryGetValue(out _morphBuffer))
            {
                return morphBufferResult.Error;
            }

            var transferBufferResult = model.Device.CreateUploadTransferBuffer(checked(jointSize + morphSize));
            if (!transferBufferResult.TryGetValue(out _transferBuffer))
            {
                return transferBufferResult.Error;
            }
        }

        var destination = _transferBuffer.MapAsSpan(true);
        if (destination.IsEmpty)
        {
            return new Error(ErrorCode.NativeFunctionFailed, "The pose's transfer buffer can't be mapped.");
        }

        pose.GetJoints(MemoryMarshal.Cast<byte, GpuModelJoint>(destination[..jointSize]));
        pose.GetMorphOffsets(MemoryMarshal.Cast<byte, GpuModelMorphOffset>(destination.Slice(jointSize, morphSize)));
        _transferBuffer.Unmap();
        if (_partBounds.Length != rig.Parts.Length)
        {
            _partBounds = new GltfBounds[rig.Parts.Length];
        }

        pose.GetPartBounds(_partBounds);
        using (var copyPass = commandBuffer.BeginCopyPass())
        {
            copyPass.UploadToDataBuffer(_transferBuffer, 0, _jointBuffer, 0, jointSize, true);
            copyPass.UploadToDataBuffer(_transferBuffer, jointSize, _morphBuffer, 0, morphSize, true);
            copyPass.End();
        }

        _uploadedRig = rig;
        return Result.Success;
    }

    public bool IsUploaded(GpuModelData model)
    {
        return _jointBuffer != null && _uploadedRig == model.Rig;
    }

    public bool TryGetJointBuffer(
        GpuModelData model,
        string function,
        [NotNullWhen(true)] out GpuDataBuffer? buffer)
    {
        return TryGetUploaded(model, function, _jointBuffer, out buffer);
    }

    public bool TryGetMorphBuffer(
        GpuModelData model,
        string function,
        [NotNullWhen(true)] out GpuDataBuffer? buffer)
    {
        return TryGetUploaded(model, function, _morphBuffer, out buffer);
    }

    private bool TryGetUploaded(
        GpuModelData model,
        string function,
        GpuDataBuffer? uploadedBuffer,
        [NotNullWhen(true)] out GpuDataBuffer? buffer)
    {
        if (uploadedBuffer != null && _uploadedRig == model.Rig)
        {
            buffer = uploadedBuffer;
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"{function} is for a pose on the GPU: call GpuModelPose.Upload each frame, before the render pass.");
        }

        buffer = null;
        return false;
    }

    private void DisposeBuffers()
    {
        _jointBuffer?.Dispose();
        _morphBuffer?.Dispose();
        _transferBuffer?.Dispose();
        _jointBuffer = null;
        _morphBuffer = null;
        _transferBuffer = null;
        _uploadedRig = null;
    }
}
