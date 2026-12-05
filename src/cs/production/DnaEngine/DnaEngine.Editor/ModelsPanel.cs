// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;
using bottlenoselabs.ImGui;
using bottlenoselabs.SDL;
using bottlenoselabs.SDL.ImGui;
using bottlenoselabs.SDL.Models3D.Gltf;

namespace bottlenoselabs.GameEngine.Editor;

// One of the game's cooked models, to look at from all sides, with its animations and shape keys. Apart from the game's own copy of it
internal sealed class ModelsPanel : IDisposable
{
    private const string NoAnimation = "None";
    private const int MaximumTextureSize = 4096;

    private readonly GpuDevice _device;
    private readonly Assets _assets;
    private readonly bool _isCollapsedAtFirst;
    private readonly OrbitCamera _camera = new();
    private readonly Dictionary<string, float> _morphWeights = [];
    private string[] _paths;
    private string? _path;
    private GpuModel? _model;
    private GpuModelPose? _pose;
    private ModelRenderer? _renderer;
    private bool _hasRendererFailed;
    private ImmutableArray<GpuModelAnimation> _namedAnimations;
    private string[] _animationNames = [];
    private string _animationName = NoAnimation;
    private float _time;
    private bool _isPlaying = true;
    private bool _isDrawn;

    public ModelsPanel(
        GpuDevice device,
        Assets assets,
        bool isCollapsedAtFirst)
    {
        _device = device;
        _assets = assets;
        _isCollapsedAtFirst = isCollapsedAtFirst;
        _paths = FindModels(assets.Directory);
        assets.Changed += OnAssetChanged;
    }

    public void Show(ImGuiOverlay overlay, TimeSpan deltaTime)
    {
        _isDrawn = false;
        Gui.SetNextWindowPosition(new Vector2(512, 180));
        Gui.SetNextWindowSize(new Vector2(420, 400));
        Gui.SetNextWindowCollapsed(_isCollapsedAtFirst);
        if (Gui.Begin("Models"))
        {
            ShowModel(overlay, deltaTime);
        }

        Gui.End();
    }

    // Before the editor itself is drawn, which shows the texture
    public void Draw(GpuCommandBuffer commandBuffer)
    {
        if (_isDrawn)
        {
            _renderer!.Draw(commandBuffer, _model!, _pose!, _camera);
        }

        _isDrawn = false;
    }

    public void Dispose()
    {
        _assets.Changed -= OnAssetChanged;
        Unload();
        _renderer?.Dispose();
    }

    // Relative to the folder with the cooked assets, with forward slashes, as they're loaded
    internal static string[] FindModels(string folder)
    {
        return !Directory.Exists(folder)
            ? []
            : Directory.EnumerateFiles(folder, "*.glb", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
                .Order(StringComparer.Ordinal)
                .ToArray();
    }

    private void OnAssetChanged(object? sender, AssetChangedEventArgs e)
    {
        if (!e.Path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _paths = FindModels(_assets.Directory);
        if (e.Path == _path && _model == null)
        {
            _path = null; // It couldn't be loaded before; a model that could reloads itself
        }
    }

    private void ShowModel(ImGuiOverlay overlay, TimeSpan deltaTime)
    {
        if (_paths.Length == 0)
        {
            Gui.TextWrapped("The game has no cooked models.");
            return;
        }

        var index = Math.Max(Array.IndexOf(_paths, _path), 0);
        Gui.Combo("Model", ref index, _paths);
        if (_paths[index] != _path)
        {
            Load(_paths[index]);
        }

        // Only now, so a game whose editor never shows a model doesn't have it
        if (_renderer == null && !_hasRendererFailed)
        {
            _hasRendererFailed = !ModelRenderer.TryCreate(_device, out _renderer);
        }

        if (_model == null || _pose == null || _renderer == null)
        {
            Gui.TextWrapped("The model can't be shown. The game's log says why.");
            return;
        }

        ShowAnimation(_model, _pose, deltaTime);
        ShowMorphTargets(_model, _pose);
        Gui.Text($"{_model.Parts.Length} parts, {_model.IndexCount / 3} triangles");
        Gui.SameLine();
        if (Gui.SmallButton("Reset view"))
        {
            _camera.Reset();
        }

        ShowImage(overlay, _renderer);
    }

    private void ShowAnimation(
        GpuModel model,
        GpuModelPose pose,
        TimeSpan deltaTime)
    {
        pose.Reset();
        if (model.Animations.Length == 0)
        {
            return;
        }

        // By name, because the model can be cooked again with others
        if (_namedAnimations != model.Animations)
        {
            _namedAnimations = model.Animations;
            _animationNames = [NoAnimation, .. model.Animations.Select(animation => animation.Name)];
        }

        var index = Math.Max(Array.IndexOf(_animationNames, _animationName), 0);
        if (Gui.Combo("Animation", ref index, _animationNames))
        {
            _time = 0;
        }

        _animationName = _animationNames[index];
        if (index == 0)
        {
            return;
        }

        var duration = (float)model.Animations[index - 1].Duration.TotalSeconds;
        if (_isPlaying && duration > 0)
        {
            _time = (_time + (float)deltaTime.TotalSeconds) % duration;
        }

        Gui.Checkbox("Play", ref _isPlaying);
        Gui.SameLine();
        if (Gui.Slider("Seconds", ref _time, 0, duration))
        {
            _isPlaying = false; // To look at the moment that the user chose
            _time = Math.Clamp(_time, 0, duration);
        }

        // Not looping: the slider's right end is the last keyframe, not the first
        pose.TrySetAnimation(_animationName, TimeSpan.FromSeconds(_time), isLooping: false);
    }

    private void ShowMorphTargets(GpuModel model, GpuModelPose pose)
    {
        foreach (var name in model.MorphTargets)
        {
            // As the animation has it, until the user sets it
            var weight = _morphWeights.GetValueOrDefault(name);
            Gui.PushId("Shape keys");
            if (Gui.Slider(name, ref weight, 0, 1))
            {
                _morphWeights[name] = weight;
            }

            Gui.PopId();
            if (_morphWeights.ContainsKey(name))
            {
                pose.TrySetMorphTarget(name, weight);
            }
        }

        if (_morphWeights.Count > 0 && Gui.SmallButton("Reset shape keys"))
        {
            _morphWeights.Clear();
        }
    }

    private void ShowImage(ImGuiOverlay overlay, ModelRenderer renderer)
    {
        // Still some of it when the controls fill the window, which scrolls then
        var size = Vector2.Max(Gui.AvailableSize, new Vector2(64, 128));
        var pixels = Vector2.Clamp(size * Gui.PixelDensity, Vector2.One, new Vector2(MaximumTextureSize));
        if (!renderer.TryResize((int)pixels.X, (int)pixels.Y))
        {
            return;
        }

        Gui.DragImage("Image", overlay.GetTexture(renderer.Texture!), size, out var drag, out var wheel);
        _camera.Turn(drag);
        _camera.ZoomIn(wheel);
        _isDrawn = true;
    }

    private void Load(string path)
    {
        Unload();
        _path = path;
        if (_device.TryLoadModel(path, out _model))
        {
            _pose = _model.CreatePose();
            // Something to see, when there is
            _animationName = _model.Animations.Length > 0 ? _model.Animations[0].Name : NoAnimation;
        }
    }

    private void Unload()
    {
        _pose?.Dispose();
        _model?.Dispose();
        _pose = null;
        _model = null;
        _path = null;
        _time = 0;
        _morphWeights.Clear();
        _camera.Reset();
    }
}
