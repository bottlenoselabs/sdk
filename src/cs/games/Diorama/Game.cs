// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Editor;
using bottlenoselabs.DnaEngine.Models3D.Gltf;
using bottlenoselabs.SDL;
using Microsoft.Extensions.Logging;

namespace Diorama;

/// <summary>
///     Draws any model, from the cooked assets or from anywhere else, with one light, a camera that the mouse turns, and windows over it with tools and how fast it is.
/// </summary>
internal sealed partial class Game(
    ApplicationOptions options,
    string modelPath,
    string? screenshotPath,
    bool isShowingTools,
    string? settingsPath) : Application(options)
{
    private const int Width = 1280;
    private const int Height = 720;

    // The camera's, from the bottom of the screen to the top, in radians
    private const float FieldOfView = 0.8f;

    private readonly Tools _tools = new();
    private readonly FrameTimes _frameTimes = new();
    private readonly MemoryHistory _memory = new();
    private readonly ArcballCamera _camera = new();
    private readonly List<string> _outsideModelPaths = [];
    private string[] _modelPaths = [];
    private Window _window = null!;
    private GpuDevice? _device;
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuGraphicsPipeline? _blendPipeline;
    private GpuTexture? _depthTexture;
    private GpuModel? _model;
    private GpuModelPose? _pose;
    private ModelInfo? _modelInfo;
    private string? _animationName;
    private GameEditor? _editor;
    private TimeSpan _time;
    private int _drawnTriangleCount;
    private int _screenHeight = Height;

    /// <summary>
    ///     Gets the process's exit code: 1 if the assets couldn't be loaded, or the screenshot couldn't be saved.
    /// </summary>
    public int ExitCode { get; private set; }

    [DeveloperCommand("The path of the model")]
    private string? Model => _model?.AssetPath;

    [DeveloperCommand("How many vertices the model has")]
    private int? Vertices => _modelInfo?.VertexCount;

    [DeveloperCommand("How many triangles the model has")]
    private int? Triangles => _modelInfo?.TriangleCount;

    [DeveloperCommand("How many triangles were drawn in the last frame", Name = "drawn")]
    private int DrawnTriangles => _drawnTriangleCount;

    [DeveloperCommand("How far the animation is, in seconds")]
    private double Time => _time.TotalSeconds;

    [DeveloperCommand("How much of the GPU's memory is used, in MB", Name = "vram")]
    private float UsedGpuMemory => _memory.Gpu.Span[_memory.LastIndex];

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "Diorama", Width = Width, Height = Height };
        _window = CreateWindow(windowOptions);
        _device = CreateGpuDevice();
        if (!_device.TryClaimWindow(_window))
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        // Cooked by Assetyard from Assets/Raw. In Debug they're reloaded when they're cooked again: this code doesn't change
        if (!_device.TryLoadGraphicsShader("Shaders/Model", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !_device.TryLoadGraphicsShader("Shaders/Model", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
        {
            ExitWithError("The assets aren't cooked. Cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Diorama");
            return;
        }

        if (!TryLoadModel(modelPath))
        {
            ExitWithError($"The model {modelPath} couldn't be loaded.");
            return;
        }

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
        var editorOptions = new GameEditorOptions
        {
            SettingsPath = GetEditorSettingsPath(),
            AssetyardCommand = GetAssetyardCommand(),
            // It would be over the model, and the time to draw its own would count too
            IsModelViewerCollapsed = true
        };
        if (GameEditor.TryCreate(_device, _window, out _editor, editorOptions))
        {
            _editor.IsShown = isShowingTools;
        }
    }

    protected override void OnEvent(in Interop.SDL_Event e)
    {
        _editor?.HandleEvent(e);

        switch ((Interop.SDL_EventType)e.type)
        {
            // One for each file that's dropped on a window
            case Interop.SDL_EventType.SDL_EVENT_DROP_FILE:
                _tools.ChosenModelPath = CString.ToString(e.drop.data);
                break;

            case Interop.SDL_EventType.SDL_EVENT_MOUSE_WHEEL when !IsMouseOnTools:
                _camera.ZoomIn(e.wheel.y);
                break;
        }
    }

    protected override void OnMouseDown(in MouseButtonEvent e)
    {
        if (e.MouseButton == MouseButton.Left && e.Window == _window && !IsMouseOnTools)
        {
            _camera.BeginDrag(e.Position, _window.Size);
        }
    }

    protected override void OnMouseMove(in MouseMoveEvent e)
    {
        if (e.Window == _window)
        {
            _camera.Drag(e.Position, _window.Size);
        }
    }

    protected override void OnMouseUp(in MouseButtonEvent e)
    {
        if (e.MouseButton == MouseButton.Left)
        {
            _camera.EndDrag();
        }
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

    protected override void OnAssetChanged(string path)
    {
        if (!path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _modelPaths = FindModels();
        if (path == _model?.AssetPath)
        {
            // Already reloaded
            _modelInfo = ModelInfo.Create(_model, Assets.GetFullPath(path), loadTime: null);
            _animationName = GetAnimationName(_model);
            CollectGarbage();
            _frameTimes.Reset();
        }
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        _tools.ChosenModelPath = ModelFileDialog.TakeChosenPath() ?? _tools.ChosenModelPath;

        // Here and not when it's chosen: the frame that it's chosen in still shows the previous one
        if (_tools.ChosenModelPath is { } path)
        {
            _tools.ChosenModelPath = null;
            _tools.HasLoadFailed = !TryLoadModel(path);
        }

        _memory.Update(deltaTime);
        _time += deltaTime * _tools.AnimationSpeed;
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _pipeline == null || _blendPipeline == null || _pose == null)
        {
            return;
        }

        _frameTimes.BeginFrame();
        _drawnTriangleCount = CountDrawnTriangles();
        ShowTools(deltaTime);
        if (screenshotPath != null)
        {
            // ImGui only shows a new window in its second frame, when it knows how big it is
            ShowTools(deltaTime);
            if (!Screenshot.TrySave(_device, _window.Swapchain!.TextureFormat, Width, Height, screenshotPath, Draw))
            {
                ExitWithError($"Saving {screenshotPath} failed.");
            }

            Exit();
            return;
        }

        var commandBuffer = _device.GetCommandBuffer();
        // No texture when the window is minimized, for example: no model to draw this frame
        _frameTimes.BeginWait();
        var hasTexture = commandBuffer.TryGetSwapchainTexture(_window, out var swapchainTexture);
        _frameTimes.EndWait();
        if (hasTexture && swapchainTexture != null)
        {
            DrawModel(commandBuffer, swapchainTexture);
        }

        // Without a texture too: the tools can be outside of the window
        _editor?.Draw(commandBuffer, swapchainTexture);

        commandBuffer.Submit();
        _frameTimes.EndDrawing();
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

    // The tools have the mouse while it's over them, or drags something in them
    private bool IsMouseOnTools => _editor is { Overlay.IsMouseCaptured: true };

    // For whoever makes it, and for the tests in tests/DnaEngine.Testing.Tests
    [DeveloperCommand("Loads a model, by its path in the cooked assets or anywhere else")]
    private void Load(string path)
    {
        if (!TryLoadModel(path))
        {
            throw new InvalidOperationException($"{path} couldn't be loaded, so the model stays.");
        }
    }

    [DeveloperCommand("Drops a file on the window, as if it was dragged there", Name = "drop")]
    private unsafe void DropFile(string path)
    {
        fixed (byte* data = Encoding.UTF8.GetBytes(path + '\0'))
        {
            var e = default(Interop.SDL_Event);
            e.drop.type = Interop.SDL_EventType.SDL_EVENT_DROP_FILE;
            e.drop.data = new CString(data);
            OnEvent(e);
        }
    }

    [DeveloperCommand("Where the camera is, from what it looks at", Name = "camera")]
    private string CameraOffset()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_camera.Offset.X:F3} {_camera.Offset.Y:F3} {_camera.Offset.Z:F3}");
    }

    [DeveloperCommand("How much memory the process has allocated, in bytes")]
    private static long Allocated()
    {
        return GC.GetTotalAllocatedBytes(true);
    }

    // If it can't be loaded, the previous one stays
    private bool TryLoadModel(string path)
    {
        path = GetModelPath(path);
        var start = Stopwatch.GetTimestamp();
        if (!_device!.TryLoadModel(path, out var model))
        {
            return false;
        }

        var loadTime = Stopwatch.GetElapsedTime(start);
        _pose?.Dispose();
        _model?.Dispose();
        _model = model;
        _pose = model.CreatePose();
        _modelInfo = ModelInfo.Create(model, Assets.GetFullPath(path), loadTime);
        _animationName = GetAnimationName(model);
        if (Path.IsPathRooted(path) && !_outsideModelPaths.Contains(path))
        {
            _outsideModelPaths.Add(path);
        }

        _modelPaths = FindModels();
        CollectGarbage();
        _tools.ResetModel();
        _frameTimes.Reset();
        return true;
    }

    // What loading a model leaves behind, such as its file, which otherwise stays until the game needs more memory. Not for a game to do while
    // it's played: it takes a moment. Measured before it too, to see in the chart how much there was
    private void CollectGarbage()
    {
        _memory.Measure();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        _memory.Measure();
    }

    // Diorama's own is Idle. Null for a model without any
    private static string? GetAnimationName(GpuModel model)
    {
        return model.Animations.Any(animation => animation.Name == "Idle") ? "Idle" : model.Animations.FirstOrDefault()?.Name;
    }

    // A cooked asset's path stays relative to their folder, as hot reload needs it. Any other file's is its full path
    private string GetModelPath(string path)
    {
        var fullPath = Assets.GetFullPath(path);
        if (!File.Exists(fullPath) && File.Exists(path))
        {
            // Relative to the folder that the game was started in
            fullPath = Path.GetFullPath(path);
        }

        var relativePath = Path.GetRelativePath(Assets.Directory, fullPath).Replace('\\', '/');
        return relativePath.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relativePath) ? fullPath : relativePath;
    }

    // The cooked ones as they're loaded, relative to their folder with forward slashes, and then those that were opened from elsewhere
    private string[] FindModels()
    {
        return Directory.EnumerateFiles(Assets.Directory, "*.glb", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Assets.Directory, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .Concat(_outsideModelPaths)
            .ToArray();
    }

    // Where the tools' windows are, for the next run. A screenshot or a test always has them in their first place
    private string? GetEditorSettingsPath()
    {
        return settingsPath != null || screenshotPath != null || IsTesting
            ? settingsPath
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
            _tools.Show(_editor.Overlay, _model!, _modelPaths, _camera);
            if (_tools.IsOpeningModel && !IsHidden)
            {
                ModelFileDialog.Show(_window);
            }

            if (_tools.ShowPerformance(_frameTimes, _memory, _model!, _modelInfo!, _drawnTriangleCount, out var isWaitingForScreen))
            {
                SetWaitingForScreen(isWaitingForScreen);
            }
        }
    }

    // With SDL's bindings directly; the idiomatic API can't change it
    private unsafe void SetWaitingForScreen(bool isWaiting)
    {
        var mode = isWaiting ? Interop.SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_VSYNC : Interop.SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_IMMEDIATE;
        if (!Interop.SDL_SetGPUSwapchainParameters(
                _device!.HandleTyped,
                _window.HandleTyped,
                Interop.SDL_GPUSwapchainComposition.SDL_GPU_SWAPCHAINCOMPOSITION_SDR,
                mode))
        {
            LogError(Logger, "The GPU driver can't change whether it waits for the screen.");
        }

        _frameTimes.Reset();
    }

    private void Draw(GpuCommandBuffer commandBuffer, GpuTexture target)
    {
        DrawModel(commandBuffer, target);
        _editor?.Draw(commandBuffer, target);
    }

    private void DrawModel(GpuCommandBuffer commandBuffer, GpuTexture target)
    {
        // Before the render pass, which can't copy
        if (_animationName != null)
        {
            _pose!.TrySetAnimation(_animationName, _time);
        }

        _tools.ApplyMorphTargets(_pose!);
        if (!TryUpdateDepthTexture(target.Width, target.Height) || !_pose!.TryUpload(commandBuffer))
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

        _screenHeight = target.Height;
        var (center, radius) = GetModelSphere();
        var cameraPosition = center + (_camera.Offset * radius);
        var view = _camera.GetView(center, radius);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, (float)target.Width / target.Height, radius * 0.02f, radius * 20);
        var viewProjection = view * projection;

        // What's see-through comes last, over everything else. With several such parts, the farthest would have to come first
        GpuGraphicsPipeline? boundPipeline = null;
        for (var pass = 0; pass < 2; pass++)
        {
            var isBlended = pass == 1;
            foreach (var part in _model!.Parts)
            {
                if (part.Material.AlphaMode == GpuModelAlphaMode.Blend != isBlended)
                {
                    continue;
                }

                var pipeline = isBlended ? _blendPipeline! : _pipeline!;
                if (pipeline != boundPipeline)
                {
                    renderPass.BindPipeline(pipeline);
                    renderPass.BindModel(_model);
                    renderPass.BindModelPose(_pose);
                    renderPass.BindModelMorphTargets(_pose);
                    boundPipeline = pipeline;
                }

                // The pose has where the part is in the model, and the model itself doesn't move: only the camera does
                commandBuffer.PushVertexShaderUniformData(new ModelVertexUniforms(viewProjection, Matrix4x4.Identity, (uint)part.FirstJoint, (uint)part.FirstMorphVertex));
                var material = part.Material;
                var baseColor = material.BaseColor;
                // Only materials with holes have a cutoff
                var alphaCutoff = material.AlphaMode == GpuModelAlphaMode.Mask ? material.AlphaCutoff : 0;
                commandBuffer.PushFragmentShaderUniformData(new ModelFragmentUniforms(
                    new Vector4(baseColor.R, baseColor.G, baseColor.B, baseColor.A),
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
                renderPass.DrawModelPart(GetLevelOfDetail(part, cameraPosition));
            }
        }

        renderPass.End();
    }

    // The camera's distance is in radiuses, so it sees the whole model, whatever its size
    private (Vector3 Center, float Radius) GetModelSphere()
    {
        var center = (_model!.BoundsMin + _model.BoundsMax) / 2;
        var radius = Math.Max(Vector3.Distance(_model.BoundsMin, _model.BoundsMax) / 2, 0.01f);
        return (center, radius);
    }

    // Fewer triangles far away, where they're less than a pixel from the part's own; or all of them. The model itself doesn't move
    private GpuModelLevelOfDetail GetLevelOfDetail(GpuModelPart part, Vector3 cameraPosition)
    {
        return _tools.IsUsingLevelsOfDetail
            ? part.GetLevelOfDetail(Matrix4x4.Identity, cameraPosition, FieldOfView, _screenHeight)
            : part.GetLevelOfDetail(0);
    }

    // For the tools to show before the model is drawn, with the height of the screen that it was drawn on last
    private int CountDrawnTriangles()
    {
        var (center, radius) = GetModelSphere();
        var cameraPosition = center + (_camera.Offset * radius);
        var count = 0;
        foreach (var part in _model!.Parts)
        {
            count += GetLevelOfDetail(part, cameraPosition).IndexCount / 3;
        }

        return count;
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
