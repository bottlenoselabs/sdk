// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.ImGui;
using bottlenoselabs.SDL;
using bottlenoselabs.SDL.ImGui;
using bottlenoselabs.SDL.Models3D.Gltf;

namespace Diorama;

/// <summary>
///     The tools' windows, and what's chosen in them. They can be docked to the sides of the game, and dragged out of it.
/// </summary>
internal sealed class Tools
{
    private static readonly string[] TextureNames = ["Base color", "Emissive", "Normal", "Metallic and roughness", "Occlusion"];

    private readonly Dictionary<string, float> _morphWeights = [];
    private bool _isPaused;
    private bool _isMorphing;
    private float _animationSpeed = 1;
    private float _turnSpeed = 0.4f;
    private Vector3 _skyColor = new(0.55f, 0.7f, 0.85f);
    private int _materialIndex;
    private int _textureIndex;

    public float AnimationSpeed => _isPaused ? 0 : _animationSpeed;

    public float TurnSpeed => _isPaused ? 0 : _turnSpeed;

    public Vector3 SkyColor => _skyColor;

    /// <summary>
    ///     Sets the shape keys to what the sliders say, instead of the animation.
    /// </summary>
    public void ApplyMorphTargets(GpuModelPose pose)
    {
        if (!_isMorphing)
        {
            return;
        }

        foreach (var (name, weight) in _morphWeights)
        {
            pose.TrySetMorphTarget(name, weight);
        }
    }

    public void Show(ImGuiOverlay overlay, GpuModel model, ref float angle, int framesPerSecond)
    {
        Gui.DockSpaceOverMainWindow();
        ShowControls(model, ref angle, framesPerSecond);
        ShowTextures(overlay, model);
    }

    private void ShowControls(GpuModel model, ref float angle, int framesPerSecond)
    {
        Gui.SetNextWindowPosition(new Vector2(16, 16));
        if (Gui.Begin("Diorama", GuiWindowFlags.AlwaysAutoResize))
        {
            Gui.Text($"{framesPerSecond} frames per second, {model.Parts.Length} parts");

            Gui.SeparatorText("Movement");
            Gui.Checkbox("Pause", ref _isPaused);
            Gui.Slider("Animation speed", ref _animationSpeed, 0, 3);
            Gui.Slider("Turn speed", ref _turnSpeed, -2, 2);
            Gui.SliderAngle("Angle", ref angle);

            Gui.SeparatorText("Look");
            Gui.ColorEdit("Sky", ref _skyColor);
            ShowMorphTargets(model);
        }

        Gui.End();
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
        Gui.SetNextWindowSize(new Vector2(300, 360));
        if (Gui.Begin("Textures"))
        {
            // Those with a texture first. The model can be reloaded with fewer
            var materials = model.Parts
                .Select(part => part.Material)
                .Distinct()
                .OrderByDescending(material => material.BaseColorTexture.Texture.Width)
                .ToArray();
            _materialIndex = Math.Clamp(_materialIndex, 0, Math.Max(materials.Length - 1, 0));
            Gui.Combo("Material", ref _materialIndex, materials.Select(material => material.Name).ToArray());
            Gui.Combo("Texture", ref _textureIndex, TextureNames);
            if (materials.Length > 0)
            {
                ShowTexture(overlay, GetTexture(materials[_materialIndex]));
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
        // A material without a texture has one of 1 by 1
        Gui.Text($"{texture.Width} by {texture.Height}, {texture.Format}");
        var available = Gui.AvailableSize;
        var scale = Math.Min(available.X / texture.Width, available.Y / texture.Height);
        if (scale > 0)
        {
            Gui.Image(overlay.GetTexture(texture), new Vector2(texture.Width, texture.Height) * scale);
        }
    }
}
