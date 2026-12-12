// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.ImGui;
using bottlenoselabs.DnaEngine.Models3D.Gltf;
using bottlenoselabs.ImGui;

namespace Diorama;

internal sealed class Tools
{
    private static readonly string[] TextureNames = ["Base color", "Emissive", "Normal", "Metallic and roughness", "Occlusion"];

    private readonly Dictionary<string, float> _morphWeights = [];
    private readonly PerformanceWindow _performance = new();
    private string[]? _namedModelPaths;
    private string[] _modelNames = [];
    private GpuModelMaterial[] _modelMaterials = [];
    private GpuModelMaterial[] _materials = [];
    private string[] _materialNames = [];
    private bool _isPaused;
    private bool _isMorphing;
    private bool _isUsingLevelsOfDetail = true;
    private bool _isCulling = true;
    private float _animationSpeed = 1;
    private Vector3 _skyColor = new(0.55f, 0.7f, 0.85f);
    private int _materialIndex;
    private int _textureIndex;

    public float AnimationSpeed => _isPaused ? 0 : _animationSpeed;

    public Vector3 SkyColor => _skyColor;

    public bool IsUsingLevelsOfDetail => _isUsingLevelsOfDetail;

    public bool IsCulling
    {
        get => _isCulling;
        set => _isCulling = value;
    }

    public string? ChosenModelPath { get; set; }

    public bool IsOpeningModel { get; private set; }

    public bool HasLoadFailed { get; set; }

    public bool IsLoadingModel { get; set; }

    public void ResetModel()
    {
        _morphWeights.Clear();
        _isMorphing = false;
        _materialIndex = 0;
    }

    public void ApplyMorphTargets(GpuModel model, GpuModelPose pose)
    {
        if (!_isMorphing)
        {
            return;
        }

        foreach (var (name, weight) in _morphWeights)
        {
            if (model.TryGetMorphTarget(name, out var morphTarget))
            {
                pose.SetMorphTarget(morphTarget, weight);
            }
        }
    }

    public void Show(
        ImGuiOverlay overlay,
        GpuModel model,
        string[] modelPaths,
        ArcballCamera camera)
    {
        ShowControls(model, modelPaths, camera);
        ShowTextures(overlay, model);
    }

    public bool ShowPerformance(
        FrameTimes times,
        MemoryHistory memory,
        ModelInfo modelInfo,
        int drawnPartCount,
        int drawnTriangleCount,
        out bool isWaitingForScreen)
    {
        return _performance.Show(times, memory, modelInfo, drawnPartCount, drawnTriangleCount, out isWaitingForScreen);
    }

    private void ShowControls(
        GpuModel model,
        string[] modelPaths,
        ArcballCamera camera)
    {
        IsOpeningModel = false;
        Gui.SetNextWindowPosition(new Vector2(16, 16));
        if (Gui.Begin("Diorama", GuiWindowFlags.AlwaysAutoResize))
        {
            if (_namedModelPaths != modelPaths)
            {
                _namedModelPaths = modelPaths;
                _modelNames = modelPaths.Select(GetModelName).ToArray();
            }

            var modelIndex = Array.IndexOf(modelPaths, model.AssetPath);
            if (Gui.Combo("Model", ref modelIndex, _modelNames))
            {
                ChosenModelPath = modelPaths[modelIndex];
            }

            Gui.SameLine();
            IsOpeningModel = Gui.SmallButton("Open...");

            if (IsLoadingModel)
            {
                Gui.Text("Loading...");
            }
            else if (HasLoadFailed)
            {
                Gui.Text("It can't be loaded. The log says why.", new Vector4(1, 0.45f, 0.4f, 1));
            }

            Gui.SeparatorText("Animation");
            Gui.Checkbox("Pause", ref _isPaused);
            Gui.Slider("Animation speed", ref _animationSpeed, 0, 3);

            Gui.SeparatorText("Camera");
            Gui.Text("Drag to turn, scroll to zoom");
            if (Gui.Button("Reset"))
            {
                camera.Reset();
            }

            Gui.SeparatorText("Look");
            Gui.ColorEdit("Sky", ref _skyColor);
            Gui.Checkbox("Levels of detail", ref _isUsingLevelsOfDetail);
            Gui.Checkbox("Culling", ref _isCulling);
            ShowMorphTargets(model);
        }

        Gui.End();
    }

    private static string GetModelName(string path)
    {
        return Path.IsPathRooted(path) ? $"{Path.GetFileName(path)} ({Path.GetFileName(Path.GetDirectoryName(path))})" : path;
    }

    private void ShowMorphTargets(GpuModel model)
    {
        if (model.MorphTargets.Length == 0)
        {
            return;
        }

        Gui.SeparatorText("Shape keys");
        Gui.Checkbox("Set them here", ref _isMorphing);
        Gui.BeginDisabled(!_isMorphing);
        foreach (var name in model.MorphTargets)
        {
            var weight = _morphWeights.GetValueOrDefault(name);
            Gui.Slider(name, ref weight, 0, 1);
            _morphWeights[name] = weight;
        }

        Gui.EndDisabled();
    }

    private void ShowTextures(ImGuiOverlay overlay, GpuModel model)
    {
        Gui.SetNextWindowPosition(new Vector2(640, 16));
        Gui.SetNextWindowSize(new Vector2(300, 156));
        if (Gui.Begin("Textures"))
        {
            if (!model.Materials.SequenceEqual(_modelMaterials))
            {
                _modelMaterials = model.Materials.ToArray();
                _materials = _modelMaterials
                    .OrderByDescending(material => material.BaseColorTexture.Texture.Width)
                    .ToArray();
                _materialNames = _materials.Select(material => material.Name).ToArray();
            }

            _materialIndex = Math.Clamp(_materialIndex, 0, Math.Max(_materials.Length - 1, 0));
            Gui.Combo("Material", ref _materialIndex, _materialNames);
            Gui.Combo("Texture", ref _textureIndex, TextureNames);
            if (_materials.Length > 0)
            {
                ShowTexture(overlay, GetTexture(_materials[_materialIndex]));
            }
        }

        Gui.End();
    }

    private GpuTexture GetTexture(GpuModelMaterial material)
    {
        var texture = _textureIndex switch
        {
            1 => material.EmissiveTexture,
            2 => material.NormalTexture,
            3 => material.MetallicRoughnessTexture,
            4 => material.OcclusionTexture,
            _ => material.BaseColorTexture
        };
        return texture.Texture;
    }

    private static void ShowTexture(ImGuiOverlay overlay, GpuTexture texture)
    {
        Gui.Text($"{texture.Width} by {texture.Height}, {texture.Format}");
        var available = Gui.AvailableSize;
        var scale = Math.Min(available.X / texture.Width, available.Y / texture.Height);
        if (scale > 0)
        {
            Gui.Image(overlay.GetTexture(texture), new Vector2(texture.Width, texture.Height) * scale);
        }
    }
}
