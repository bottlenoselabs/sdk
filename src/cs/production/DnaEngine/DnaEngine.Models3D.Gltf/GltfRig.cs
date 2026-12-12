// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class GltfRig
{
    public required GltfRigNode[] Nodes { get; init; }

    public required int[] NodeOrder { get; init; }

    public required GltfJoint[] Joints { get; init; }

    public required GltfRigPart[] Parts { get; init; }

    public required GltfJointBox[] JointBoxes { get; init; }

    public required float[] RestMorphWeights { get; init; }

    public required int[] MorphTargetOfWeight { get; init; }

    public required string[] MorphTargets { get; init; }

    public required GltfRigMorph[] Morphs { get; init; }

    public required GpuModelMorphOffset[] MorphTargetOffsets { get; init; }

    public required GltfBounds[] MorphTargetBounds { get; init; }

    public required int MorphOffsetCount { get; init; }

    public required GltfRigChannel[] Channels { get; init; }

    public required float[] KeyframeTimes { get; init; }

    public required Vector4[] KeyframeValues { get; init; }

    public required GltfRigAnimation[] Animations { get; init; }

    public required string[] AnimationNames { get; init; }

    public static GltfRig Create(GltfModel model)
    {
        var nodes = new GltfRigNode[model.Nodes.Length];
        var weightCount = 0;
        for (var i = 0; i < nodes.Length; i++)
        {
            var node = model.Nodes[i];
            nodes[i] = new GltfRigNode(node.Parent, node.Rest, node.Matrix, weightCount, node.MorphWeights.Length);
            weightCount += node.MorphWeights.Length;
        }

        var restWeights = new float[weightCount];
        var targetOfWeight = new int[weightCount];
        var morphTargets = new List<string>();
        for (var i = 0; i < nodes.Length; i++)
        {
            var node = model.Nodes[i];
            for (var j = 0; j < node.MorphWeights.Length; j++)
            {
                var weight = nodes[i].FirstMorphWeight + j;
                restWeights[weight] = node.MorphWeights[j];
                targetOfWeight[weight] = j < node.MorphNames.Length ? GetIndex(morphTargets, node.MorphNames[j]) : -1;
            }
        }

        var (morphs, morphTargetOffsets, morphTargetBounds) = CreateMorphs(model);
        var (channels, times, values, animations) = CreateAnimations(model, nodes);
        return new GltfRig
        {
            Nodes = nodes,
            NodeOrder = model.NodeOrder,
            Joints = model.Joints,
            Parts = CreateParts(model),
            JointBoxes = [.. model.JointBoxes],
            RestMorphWeights = restWeights,
            MorphTargetOfWeight = targetOfWeight,
            MorphTargets = [.. morphTargets],
            Morphs = morphs,
            MorphTargetOffsets = morphTargetOffsets,
            MorphTargetBounds = morphTargetBounds,
            MorphOffsetCount = model.MorphOffsetCount,
            Channels = channels,
            KeyframeTimes = times,
            KeyframeValues = values,
            Animations = animations,
            AnimationNames = [.. model.Animations.Select(animation => animation.Name)]
        };
    }

    public int FindAnimation(string name)
    {
        return Array.IndexOf(AnimationNames, name);
    }

    public int FindMorphTarget(string name)
    {
        return Array.IndexOf(MorphTargets, name);
    }

    private static int GetIndex(List<string> names, string name)
    {
        var index = names.IndexOf(name);
        if (index >= 0)
        {
            return index;
        }

        names.Add(name);
        return names.Count - 1;
    }

    private static GltfRigPart[] CreateParts(GltfModel model)
    {
        var parts = new GltfRigPart[model.Parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var part = model.Parts[i];
            var morph = -1;
            for (var j = 0; j < model.Morphs.Length && part.FirstMorphVertex > 0; j++)
            {
                if (model.Morphs[j].FirstVertex == part.FirstMorphVertex)
                {
                    morph = j;
                    break;
                }
            }

            parts[i] = new GltfRigPart(
                part.FirstJointBox,
                part.JointBoxCount,
                morph,
                new GltfBounds(part.BoundsMin, part.BoundsMax));
        }

        return parts;
    }

    private static (GltfRigMorph[] Morphs, GpuModelMorphOffset[] Offsets, GltfBounds[] TargetBounds) CreateMorphs(GltfModel model)
    {
        var morphs = new GltfRigMorph[model.Morphs.Length];
        var offsetCount = model.Morphs.Sum(morph => (long)morph.Targets.Length * morph.VertexCount);
        var offsets = new GpuModelMorphOffset[checked((int)offsetCount)];
        var targetBounds = new GltfBounds[model.Morphs.Sum(morph => morph.Targets.Length)];
        var firstOffset = 0;
        var firstTargetBounds = 0;
        for (var i = 0; i < morphs.Length; i++)
        {
            var morph = model.Morphs[i];
            morphs[i] = new GltfRigMorph(
                morph.Node,
                morph.FirstVertex,
                morph.VertexCount,
                firstOffset,
                morph.Targets.Length,
                firstTargetBounds);
            foreach (var target in morph.Targets)
            {
                var targetOffsets = target.AsSpan(0, Math.Min(target.Length, morph.VertexCount));
                targetOffsets.CopyTo(offsets.AsSpan(firstOffset));
                firstOffset += morph.VertexCount;

                var bounds = new GltfBounds(Vector3.Zero, Vector3.Zero);
                foreach (ref readonly var offset in targetOffsets)
                {
                    bounds = bounds.With(offset.Position);
                }

                targetBounds[firstTargetBounds++] = bounds;
            }
        }

        return (morphs, offsets, targetBounds);
    }

    private static (GltfRigChannel[] Channels, float[] Times, Vector4[] Values, GltfRigAnimation[] Animations) CreateAnimations(
        GltfModel model,
        GltfRigNode[] nodes)
    {
        var channels = new List<GltfRigChannel>();
        var times = new List<float>();
        var values = new List<Vector4>();
        var animations = new GltfRigAnimation[model.Animations.Length];
        for (var i = 0; i < animations.Length; i++)
        {
            var animation = model.Animations[i];
            animations[i] = new GltfRigAnimation(channels.Count, animation.Channels.Length, animation.Duration);
            foreach (var channel in animation.Channels)
            {
                var morphWeight = channel.Property == GltfProperty.MorphWeight ? nodes[channel.Node].FirstMorphWeight + channel.MorphTarget : -1;
                channels.Add(new GltfRigChannel(
                    channel.Node,
                    channel.Property,
                    channel.Interpolation,
                    times.Count,
                    channel.Times.Length,
                    values.Count,
                    morphWeight));
                times.AddRange(channel.Times);
                values.AddRange(channel.Values);
            }
        }

        return ([.. channels], [.. times], [.. values], animations);
    }
}
