// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class GltfPose
{
    private GltfTransform[] _transforms = [];
    private GltfTransform[] _animated = [];
    private Matrix4x4[] _matrices = [];
    private float[] _weights = [];
    private float[] _animatedWeights = [];

    public GltfPose(GltfRig rig)
    {
        SetRig(rig);
    }

    public GltfRig Rig { get; private set; }

    [MemberNotNull(nameof(Rig))]
    public void SetRig(GltfRig rig)
    {
        Rig = rig;
        var nodeCount = rig.Nodes.Length;
        if (_transforms.Length < nodeCount)
        {
            _transforms = new GltfTransform[nodeCount];
            _animated = new GltfTransform[nodeCount];
            _matrices = new Matrix4x4[nodeCount];
        }

        var weightCount = rig.RestMorphWeights.Length;
        if (_weights.Length < weightCount)
        {
            _weights = new float[weightCount];
            _animatedWeights = new float[weightCount];
        }

        Reset();
    }

    public void Reset()
    {
        SetToRest(Transforms, Weights);
    }

    public void Blend(
        int animationIndex,
        TimeSpan time,
        float weight,
        bool isLooping)
    {
        var animation = Rig.Animations[animationIndex];
        var ticks = time.Ticks;
        if (isLooping)
        {
            var duration = animation.Duration.Ticks;
            ticks = duration > 0 ? ((ticks % duration) + duration) % duration : 0;
        }

        var animated = _animated.AsSpan(0, Rig.Nodes.Length);
        var animatedWeights = _animatedWeights.AsSpan(0, Rig.RestMorphWeights.Length);
        SetToRest(animated, animatedWeights);
        var seconds = (float)TimeSpan.FromTicks(ticks).TotalSeconds;
        foreach (ref readonly var channel in Rig.Channels.AsSpan(animation.FirstChannel, animation.ChannelCount))
        {
            var value = Sample(channel, seconds);
            ref var transform = ref animated[channel.Node];
            switch (channel.Property)
            {
                case GltfProperty.Translation:
                    transform.Translation = value.AsVector3();
                    break;
                case GltfProperty.Rotation:
                    transform.Rotation = value.AsQuaternion();
                    break;
                case GltfProperty.MorphWeight:
                    animatedWeights[channel.MorphWeight] = value.X;
                    break;
                default:
                    transform.Scale = value.AsVector3();
                    break;
            }
        }

        weight = Math.Clamp(weight, 0, 1);
        var transforms = Transforms;
        for (var i = 0; i < transforms.Length; i++)
        {
            transforms[i] = weight < 1 ? GltfTransform.Lerp(transforms[i], animated[i], weight) : animated[i];
        }

        var weights = Weights;
        for (var i = 0; i < weights.Length; i++)
        {
            weights[i] = float.Lerp(weights[i], animatedWeights[i], weight);
        }
    }

    public void SetMorphTarget(int morphTarget, float weight)
    {
        var targetOfWeight = Rig.MorphTargetOfWeight;
        var weights = Weights;
        for (var i = 0; i < weights.Length; i++)
        {
            if (targetOfWeight[i] == morphTarget)
            {
                weights[i] = weight;
            }
        }
    }

    public void GetJoints(Span<GpuModelJoint> joints)
    {
        var nodes = Rig.Nodes;
        var transforms = Transforms;
        var matrices = _matrices.AsSpan(0, nodes.Length);
        foreach (var i in Rig.NodeOrder)
        {
            ref readonly var node = ref nodes[i];
            var matrix = node.Matrix ?? transforms[i].ToMatrix();
            matrices[i] = node.Parent >= 0 ? matrix * matrices[node.Parent] : matrix;
        }

        var rigJoints = Rig.Joints;
        for (var i = 0; i < rigJoints.Length; i++)
        {
            joints[i] = new GpuModelJoint(rigJoints[i].InverseBind * matrices[rigJoints[i].Node]);
        }
    }

    public void GetMorphOffsets(Span<GpuModelMorphOffset> offsets)
    {
        offsets.Clear();
        var weights = Weights;
        foreach (ref readonly var morph in Rig.Morphs.AsSpan())
        {
            var vertices = offsets.Slice(morph.FirstVertex, morph.VertexCount);
            ref readonly var node = ref Rig.Nodes[morph.Node];
            var targetCount = Math.Min(morph.TargetCount, node.MorphWeightCount);
            for (var target = 0; target < targetCount; target++)
            {
                var weight = weights[node.FirstMorphWeight + target];
                if (weight == 0)
                {
                    continue;
                }

                var targetOffsets = Rig.MorphTargetOffsets.AsSpan(morph.FirstTargetOffset + (target * morph.VertexCount), morph.VertexCount);
                for (var i = 0; i < vertices.Length; i++)
                {
                    vertices[i].Position += targetOffsets[i].Position * weight;
                    vertices[i].Normal += targetOffsets[i].Normal * weight;
                }
            }
        }
    }

    private Span<GltfTransform> Transforms => _transforms.AsSpan(0, Rig.Nodes.Length);

    private Span<float> Weights => _weights.AsSpan(0, Rig.RestMorphWeights.Length);

    private static Vector4 GetValue(
        GltfInterpolation interpolation,
        ReadOnlySpan<Vector4> values,
        int i)
    {
        return values[interpolation == GltfInterpolation.CubicSpline ? (i * 3) + 1 : i];
    }

    private void SetToRest(Span<GltfTransform> transforms, Span<float> weights)
    {
        var nodes = Rig.Nodes;
        for (var i = 0; i < transforms.Length; i++)
        {
            transforms[i] = nodes[i].Rest;
        }

        Rig.RestMorphWeights.CopyTo(weights);
    }

    private Vector4 Sample(in GltfRigChannel channel, float time)
    {
        var times = Rig.KeyframeTimes.AsSpan(channel.FirstTime, channel.TimeCount);
        var values = Rig.KeyframeValues.AsSpan(channel.FirstValue, channel.ValueCount);
        var interpolation = channel.Interpolation;
        var last = times.Length - 1;
        if (!(time > times[0]))
        {
            return GetValue(interpolation, values, 0);
        }

        if (time >= times[last])
        {
            return GetValue(interpolation, values, last);
        }

        var i = times.BinarySearch(time);
        i = i < 0 ? ~i - 1 : i;
        var length = times[i + 1] - times[i];
        var amount = length > 0 ? (time - times[i]) / length : 0;
        switch (interpolation)
        {
            case GltfInterpolation.Step:
                return GetValue(interpolation, values, i);
            case GltfInterpolation.CubicSpline:
                var (squared, cubed) = (amount * amount, amount * amount * amount);
                var value = (GetValue(interpolation, values, i) * ((2 * cubed) - (3 * squared) + 1)) +
                            (values[(i * 3) + 2] * length * (cubed - (2 * squared) + amount)) +
                            (GetValue(interpolation, values, i + 1) * ((3 * squared) - (2 * cubed))) +
                            (values[(i + 1) * 3] * length * (cubed - squared));
                return channel.Property == GltfProperty.Rotation ? Vector4.Normalize(value) : value;
            default:
                return channel.Property == GltfProperty.Rotation
                    ? Quaternion.Slerp(GetValue(interpolation, values, i).AsQuaternion(), GetValue(interpolation, values, i + 1).AsQuaternion(), amount).AsVector4()
                    : Vector4.Lerp(GetValue(interpolation, values, i), GetValue(interpolation, values, i + 1), amount);
        }
    }
}
