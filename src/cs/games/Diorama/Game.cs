// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using System.Reflection;
using bottlenoselabs.GameEngine.Editor;
using bottlenoselabs.SDL;
using bottlenoselabs.SDL.Models3D.Gltf;
using Microsoft.Extensions.Logging;

namespace Diorama;

/// <summary>
///     Draws a model from the cooked assets, turning around, with one light, and a window with tools over it.
/// </summary>
internal sealed partial class Game(ApplicationOptions options, string? screenshotPath, bool isShowingTools) : Application(options)
{
    private readonly Tools _tools = new();
    private Window _window = null!;
    private GpuDevice? _device;
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuGraphicsPipeline? _blendPipeline;
    private GpuTexture? _depthTexture;
    private GpuModel? _model;
    private GpuModelPose? _pose;
    private GameEditor? _editor;
    private TimeSpan _time;
    private float _angle = 0.6f;

    /// <summary>
    ///     Gets the process's exit code: 1 if the assets couldn't be loaded, or the screenshot couldn't be saved.
    /// </summary>
    public int ExitCode { get; private set; }

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "Diorama", Width = 960, Height = 600 };
        _window = CreateWindow(windowOptions);
        _device = CreateGpuDevice();
        if (!_device.TryClaimWindow(_window))
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        // Cooked by Assetyard from Assets/Raw. In Debug they're reloaded when they're cooked again: this code doesn't change
        if (!_device.TryLoadGraphicsShader("Shaders/Model.vert", out _vertexShader) ||
            !_device.TryLoadGraphicsShader("Shaders/Model.frag", out _fragmentShader) ||
            !_device.TryLoadModel("Models/Diorama.glb", out _model))
        {
            ExitWithError("The assets aren't cooked. Cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Diorama");
            return;
        }

        _pose = _model.CreatePose();

        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _vertexShader,
            FragmentShader = _fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList,
            IsEnabledDepthStencilRenderTarget = true,
            DepthStencilRenderTargetFormat = _device.SupportedDepthStencilTargetFormat
        };
        pipelineOptions.SetRenderTargetColor(_window.Swapchain!);
        pipelineOptions.SetVertexAttributes<GpuModelVertex>();
        pipelineOptions.SetVertexBufferDescription<GpuModelVertex>();
        pipelineOptions.RasterizerState.CullMode = GpuGraphicsPipelineCullMode.Back;
        pipelineOptions.RasterizerState.FrontFace = GpuGraphicsPipelineFrontFace.CounterClockwise;
        pipelineOptions.DepthStencilState.IsEnabledDepthTest = true;
        pipelineOptions.DepthStencilState.IsEnabledDepthWrite = true;
        pipelineOptions.DepthStencilState.CompareOp = GpuCompareOp.Less;
        if (!_device.TryCreateGraphicsPipeline(pipelineOptions, out _pipeline))
        {
            ExitWithError("Creating the pipeline failed.");
            return;
        }

        // For see-through materials: mixed with what's behind them, and they don't hide each other
        pipelineOptions.DepthStencilState.IsEnabledDepthWrite = false;
        var blendState = pipelineOptions.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.SourceAlpha;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = Interop.SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = Interop.SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        if (!_device.TryCreateGraphicsPipeline(pipelineOptions, out _blendPipeline))
        {
            ExitWithError("Creating the pipeline for see-through materials failed.");
            return;
        }

        // Not for a screenshot of only the model: the editor also starts Assetyard
        if (screenshotPath != null && !isShowingTools)
        {
            return;
        }

        // Without ImGui's native library there's no editor, and the rest works; it logs that
        var editorOptions = new GameEditorOptions { SettingsPath = GetEditorSettingsPath(), AssetyardCommand = GetAssetyardCommand() };
        if (GameEditor.TryCreate(_device, _window, out _editor, editorOptions))
        {
            _editor.IsShown = isShowingTools;
        }
    }

    protected override void OnEvent(in Interop.SDL_Event e)
    {
        _editor?.HandleEvent(e);
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        switch (e.Key)
        {
            case KeyboardKey.F1 when _editor != null:
                _editor.IsShown = !_editor.IsShown;
                break;

            // Escape also stops typing in the editor
            case KeyboardKey.Escape when _editor is not { Overlay.IsKeyboardCaptured: true }:
                Exit();
                break;
        }
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        _time += deltaTime * _tools.AnimationSpeed;
        // Within one turn, for the tools' slider
        _angle = MathF.IEEERemainder(_angle + ((float)deltaTime.TotalSeconds * _tools.TurnSpeed), MathF.Tau);
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _pipeline == null || _blendPipeline == null || _pose == null)
        {
            return;
        }

        ShowTools(deltaTime);
        if (screenshotPath != null)
        {
            // ImGui only shows a new window in its second frame, when it knows how big it is
            ShowTools(deltaTime);
            if (!Screenshot.TrySave(_device, _window.Swapchain!.TextureFormat, 960, 600, screenshotPath, Draw))
            {
                ExitWithError($"Saving {screenshotPath} failed.");
            }

            Exit();
            return;
        }

        var commandBuffer = _device.GetCommandBuffer();
        // No texture when the window is minimized, for example: no model to draw this frame
        if (commandBuffer.TryGetSwapchainTexture(_window, out var swapchainTexture))
        {
            DrawModel(commandBuffer, swapchainTexture);
        }

        // Without a texture too: the tools can be outside of the window
        _editor?.Draw(commandBuffer, swapchainTexture);

        commandBuffer.Submit();
    }

    protected override void OnExit()
    {
        _editor?.Dispose();
        _pose?.Dispose();
        _model?.Dispose();
        _depthTexture?.Dispose();
        _blendPipeline?.Dispose();
        _pipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window.Dispose();
    }

    // For the tests in tests/SDL.Testing.Tests
    protected override string? OnTestCommand(string name, string argument)
    {
        return name == "angle" ? _angle.ToString(CultureInfo.InvariantCulture) : null;
    }

    // Where the tools' windows are, for the next run. A screenshot or a test always has them in their first place
    private string? GetEditorSettingsPath()
    {
        return screenshotPath != null || IsTesting
            ? null
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Diorama", "Tools.ini");
    }

    // Assetyard from source, in Debug; see Diorama.csproj
    private static string[]? GetAssetyardCommand()
    {
        var path = typeof(Game).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "Diorama.Assetyard")?.Value;
        return path == null ? null : ["dotnet", path];
    }

    private void ShowTools(TimeSpan deltaTime)
    {
        _editor?.BeginFrame(deltaTime);
        if (_editor is { IsShown: true })
        {
            _tools.Show(_editor.Overlay, _model!, ref _angle, FramesPerSecond);
        }
    }

    private void Draw(GpuCommandBuffer commandBuffer, GpuTexture target)
    {
        DrawModel(commandBuffer, target);
        _editor?.Draw(commandBuffer, target);
    }

    private void DrawModel(GpuCommandBuffer commandBuffer, GpuTexture target)
    {
        // Before the render pass, which can't copy. The model has no such animation while its script is being changed, for example: then
        // it stays as it is
        _pose!.TrySetAnimation("Idle", _time);
        _tools.ApplyMorphTargets(_pose);
        if (!TryUpdateDepthTexture(target.Width, target.Height) || !_pose.TryUpload(commandBuffer))
        {
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(
            new GpuRenderTargetInfoDepthStencil
            {
                Texture = _depthTexture,
                ClearDepth = 1,
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.DontCare,
                StencilLoadOperation = GpuRenderTargetLoadOperation.DontCare,
                StencilStoreOp = GpuRenderTargetStoreOp.DontCare,
                IsTextureCycled = true
            },
            new GpuRenderTargetInfoColor
            {
                Texture = target,
                ClearColor = new Rgba32F(_tools.SkyColor.X, _tools.SkyColor.Y, _tools.SkyColor.Z, 1),
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store
            });

        // Far enough to see the whole model, whatever its size
        var center = (_model!.BoundsMin + _model.BoundsMax) / 2;
        var radius = Math.Max(Vector3.Distance(_model.BoundsMin, _model.BoundsMax) / 2, 0.01f);
        var cameraPosition = center + (Vector3.Normalize(new Vector3(0, 0.6f, 1)) * radius * 2.6f);
        var view = Matrix4x4.CreateLookAt(cameraPosition, center, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(0.8f, (float)target.Width / target.Height, radius * 0.1f, radius * 10);
        var world = Matrix4x4.CreateRotationY(_angle, center);

        // What's see-through comes last, over everything else. With several such parts, the farthest would have to come first
        GpuGraphicsPipeline? boundPipeline = null;
        foreach (var part in _model.Parts.OrderBy(part => part.Material.AlphaMode == GpuModelAlphaMode.Blend))
        {
            var isBlended = part.Material.AlphaMode == GpuModelAlphaMode.Blend;
            var pipeline = isBlended ? _blendPipeline! : _pipeline!;
            if (pipeline != boundPipeline)
            {
                renderPass.BindPipeline(pipeline);
                renderPass.BindModel(_model);
                renderPass.BindModelPose(_pose);
                renderPass.BindModelMorphTargets(_pose);
                boundPipeline = pipeline;
            }

            // The pose has where the part is in the model. The model itself only turns, and so do its normals
            commandBuffer.PushVertexShaderUniformData(new VertexUniforms(world * view * projection, world, part.FirstJoint, part.FirstMorphVertex));
            // Only materials with holes have a cutoff
            var material = part.Material;
            var alphaCutoff = material.AlphaMode == GpuModelAlphaMode.Mask ? material.AlphaCutoff : 0;
            commandBuffer.PushFragmentShaderUniformData(new FragmentUniforms(
                material.BaseColor,
                new Vector4(material.Emissive, 0),
                cameraPosition,
                alphaCutoff,
                material.NormalScale,
                material.Metallic,
                material.Roughness,
                material.OcclusionStrength,
                isBlended ? 0 : 1));
            renderPass.BindModelTexture(material.BaseColorTexture, 0);
            renderPass.BindModelTexture(material.EmissiveTexture, 1);
            renderPass.BindModelTexture(material.NormalTexture, 2);
            renderPass.BindModelTexture(material.MetallicRoughnessTexture, 3);
            renderPass.BindModelTexture(material.OcclusionTexture, 4);
            renderPass.DrawModelPart(part);
        }

        renderPass.End();
    }

    // The depth texture has the size of what's drawn into, so a new one when the window's size changes
    private bool TryUpdateDepthTexture(int width, int height)
    {
        if (_depthTexture != null && _depthTexture.Width == width && _depthTexture.Height == height)
        {
            return true;
        }

        _depthTexture?.Dispose();
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = _device!.SupportedDepthStencilTargetFormat,
            Usage = GpuTextureUsages.DepthStencilRenderTarget,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return _device.TryCreateTexture(textureOptions, out _depthTexture);
    }

    private void ExitWithError(string message)
    {
        LogError(Logger, message);
        ExitCode = 1;
        Exit();
    }

    [LoggerMessage(LogLevel.Error, "{Message}")]
    private static partial void LogError(ILogger logger, string message);
}
