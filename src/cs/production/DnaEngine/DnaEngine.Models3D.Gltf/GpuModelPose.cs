// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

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

    public GpuModel Model { get; }

    public void Reset()
    {
        Update();
        _pose.Reset();
    }

    public bool TrySetAnimation(
        string name,
        TimeSpan time,
        bool isLooping = true)
    {
        return TryBlendAnimation(name, time, 1, isLooping);
    }

    public bool TryBlendAnimation(
        string name,
        TimeSpan time,
        float weight,
        bool isLooping = true)
    {
        Update();
        return _pose.TryBlend(name, time, weight, isLooping);
    }

    public bool TrySetMorphTarget(string name, float weight)
    {
        if (Checks.IsEnabled && !float.IsFinite(weight))
        {
            Checks.Fail($"GpuModelPose.TrySetMorphTarget takes a finite weight, not {weight}.");
            return false;
        }

        Update();
        return _pose.TrySetMorphTarget(name, weight);
    }

    public Result Upload(GpuCommandBuffer commandBuffer)
    {
        if (IsDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("GpuModelPose.Upload is for a pose that isn't disposed, and this one was disposed.");
            }

            return new Error(ErrorCode.Disposed, "The model pose is disposed.");
        }

        Update();

        var jointSize = checked(_source.Joints.Length * Unsafe.SizeOf<GpuModelJoint>());
        var morphSize = checked(_source.MorphOffsetCount * Unsafe.SizeOf<GpuModelMorphOffset>());
        if (_jointBuffer == null || _morphBuffer == null || _transferBuffer == null)
        {
            DisposeBuffers();
            var name = Path.GetFileName(Model.AssetPath);
            var jointBufferResult = Model.Device.CreateDataBuffer<GpuModelJoint>(_source.Joints.Length, name, GpuDataBufferUsages.GraphicsStorageRead);
            if (!jointBufferResult.TryGetValue(out _jointBuffer))
            {
                return jointBufferResult.Error;
            }

            var morphBufferResult = Model.Device.CreateDataBuffer<GpuModelMorphOffset>(_source.MorphOffsetCount, name, GpuDataBufferUsages.GraphicsStorageRead);
            if (!morphBufferResult.TryGetValue(out _morphBuffer))
            {
                return morphBufferResult.Error;
            }

            var transferBufferResult = Model.Device.CreateUploadTransferBuffer(checked(jointSize + morphSize));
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
        return Result.Success;
    }

    internal bool TryGetJointBuffer(string function, [NotNullWhen(true)] out GpuDataBuffer? buffer)
    {
        return TryGetUploaded(function, _jointBuffer, out buffer);
    }

    internal bool TryGetMorphBuffer(string function, [NotNullWhen(true)] out GpuDataBuffer? buffer)
    {
        return TryGetUploaded(function, _morphBuffer, out buffer);
    }

    private bool TryGetUploaded(
        string function,
        GpuDataBuffer? uploadedBuffer,
        [NotNullWhen(true)] out GpuDataBuffer? buffer)
    {
        if (uploadedBuffer != null && _uploadedSource == Model.Source)
        {
            buffer = uploadedBuffer;
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"{function} is for a pose on the GPU: call GpuModelPose.TryUpload each frame, before the render pass.");
        }

        buffer = null;
        return false;
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            DisposeBuffers();
        }
    }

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
