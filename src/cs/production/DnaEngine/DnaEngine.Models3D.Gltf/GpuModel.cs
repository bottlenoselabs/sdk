// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public readonly struct GpuModel : IEquatable<GpuModel>, IDisposable
{
    internal GpuModel(int index, int version)
    {
        Index = index;
        Version = version;
    }

    public int Index { get; }

    public int Version { get; }

    public bool IsValid => Version > 0;

    public bool IsLoaded => GpuModelStore.TryGet(this, out _);

    public string AssetPath => GpuModelStore.TryGet(this, "GpuModel.AssetPath", out var data) ? data.AssetPath : string.Empty;

    public ReadOnlySpan<GpuModelPart> Parts => GpuModelStore.TryGet(this, "GpuModel.Parts", out var data) ? data.Parts : [];

    public ReadOnlySpan<GpuModelMaterial> Materials => GpuModelStore.TryGet(this, "GpuModel.Materials", out var data) ? data.Materials : [];

    public ReadOnlySpan<GpuModelAnimation> Animations => GpuModelStore.TryGet(this, "GpuModel.Animations", out var data) ? data.Animations : [];

    public ReadOnlySpan<string> MorphTargets => GpuModelStore.TryGet(this, "GpuModel.MorphTargets", out var data) ? data.Rig.MorphTargets : [];

    public int VertexCount => GpuModelStore.TryGet(this, "GpuModel.VertexCount", out var data) ? data.VertexCount : 0;

    public int IndexCount => GpuModelStore.TryGet(this, "GpuModel.IndexCount", out var data) ? data.IndexCount : 0;

    public Vector3 BoundsMin => GpuModelStore.TryGet(this, "GpuModel.BoundsMin", out var data) ? data.BoundsMin : Vector3.Zero;

    public Vector3 BoundsMax => GpuModelStore.TryGet(this, "GpuModel.BoundsMax", out var data) ? data.BoundsMax : Vector3.Zero;

    public static bool operator ==(GpuModel left, GpuModel right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(GpuModel left, GpuModel right)
    {
        return !left.Equals(right);
    }

    public bool TryGetAnimation(string name, out GpuModelAnimation animation)
    {
        if (GpuModelStore.TryGet(this, "GpuModel.TryGetAnimation", out var data))
        {
            var index = data.Rig.FindAnimation(name);
            if (index >= 0)
            {
                animation = data.Animations[index];
                return true;
            }
        }

        animation = default;
        return false;
    }

    public bool TryGetMorphTarget(string name, out int morphTarget)
    {
        morphTarget = GpuModelStore.TryGet(this, "GpuModel.TryGetMorphTarget", out var data) ? data.Rig.FindMorphTarget(name) : -1;
        return morphTarget >= 0;
    }

    public GpuModelPose CreatePose()
    {
        return GpuModelStore.AddPose(this);
    }

    public void Unload()
    {
        GpuModelStore.Remove(this);
    }

    void IDisposable.Dispose()
    {
        Unload();
    }

    public bool Equals(GpuModel other)
    {
        return Index == other.Index && Version == other.Version;
    }

    public override bool Equals(object? obj)
    {
        return obj is GpuModel other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Index, Version);
    }

    public override string ToString()
    {
        return IsValid ? string.Create(CultureInfo.InvariantCulture, $"Model {Index} v{Version}") : "No model";
    }
}
