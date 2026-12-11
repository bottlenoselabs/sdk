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

internal sealed partial class Game(
    ApplicationOptions options,
    string modelPath,
    string? screenshotPath,
    bool isShowingTools,
    string? settingsPath) : Application(options)
{
    private const int Width = 1280;
    private const int Height = 720;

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
    private GpuModel _model;
    private LoadJob<GpuModel> _loadModelJob;
    private string? _loadModelPath;
    private long _loadModelStart;
    private GpuModelPose _pose;
    private ModelInfo? _modelInfo;
    private GpuModelAnimation? _animation;
    private GameEditor? _editor;
    private TimeSpan _time;
    private int _drawnTriangleCount;
    private int _screenHeight = Height;

    public int ExitCode { get; private set; }

    [DeveloperCommand("The path of the model")]
    private string? Model => _model.IsLoaded ? _model.AssetPath : null;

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

    [DeveloperCommand("Whether the model that was chosen is loading, failed to load, or loaded", Name = "loading")]
    private string LoadingState => _tools.IsLoadingModel || _tools.ChosenModelPath != null ? "loading" : _tools.HasLoadFailed ? "failed" : "loaded";

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "Diorama", Width = Width, Height = Height };
        var windowResult = CreateWindow(windowOptions);
        if (!windowResult.TryGetValue(out var window))
        {
            ExitWithError(windowResult.Error.Message);
            return;
        }

        _window = window;
        var deviceResult = CreateGpuDevice();
        if (!deviceResult.TryGetValue(out _device))
        {
            ExitWithError(deviceResult.Error.Message);
            return;
        }

        if (_device.ClaimWindow(_window).IsError)
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        if (!_device.LoadGraphicsShader("Shaders/Model", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !_device.LoadGraphicsShader("Shaders/Model", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        if (!_device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline))
        {
            ExitWithError("Creating the pipeline failed.");
            return;
        }

        pipelineOptions.DepthStencilState.IsEnabledDepthWrite = false;
        var blendState = pipelineOptions.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.SourceAlpha;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = Interop.SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.One;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = Interop.SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        if (!_device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _blendPipeline))
        {
            ExitWithError("Creating the pipeline for see-through materials failed.");
            return;
        }

        if (screenshotPath != null && !isShowingTools)
        {
            return;
        }

        var editorOptions = new GameEditorOptions
        {
            SettingsPath = GetEditorSettingsPath(),
            AssetyardCommand = GetAssetyardCommand(),
            IsModelViewerCollapsed = true
        };
        if (GameEditor.Create(_device, _window, editorOptions).TryGetValue(out _editor))
        {
            _editor.IsShown = isShowingTools;
        }
    }

    protected override void OnEvent(in Interop.SDL_Event e)
    {
        _editor?.HandleEvent(e);

        switch ((Interop.SDL_EventType)e.type)
        {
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
        if (_model.IsLoaded && path == _model.AssetPath)
        {
            _modelInfo = ModelInfo.Create(_model, Assets.GetFullPath(path), loadTime: null);
            _animation = GetAnimation(_model);
            CollectGarbage();
            _frameTimes.Reset();
        }
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        _tools.ChosenModelPath = ModelFileDialog.TakeChosenPath() ?? _tools.ChosenModelPath;

        if (_loadModelJob.IsDone)
        {
            TakeLoadedModel();
        }
        else if (!_loadModelJob.IsValid && _tools.ChosenModelPath is { } path)
        {
            _tools.ChosenModelPath = null;
            LoadModelAsJob(path);
        }

        _memory.Update(deltaTime);
        _time += deltaTime * _tools.AnimationSpeed;
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _pipeline == null || _blendPipeline == null || !_pose.IsCreated)
        {
            return;
        }

        _frameTimes.BeginFrame();
        _drawnTriangleCount = CountDrawnTriangles();
        ShowTools(deltaTime);
        if (screenshotPath != null)
        {
            ShowTools(deltaTime);
            if (!Screenshot.TrySave(_device, _window.Swapchain!.TextureFormat, Width, Height, screenshotPath, Draw))
            {
                ExitWithError($"Saving {screenshotPath} failed.");
            }

            Exit();
            return;
        }

        if (!_device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        _frameTimes.BeginWait();
        var hasTexture = commandBuffer.TryGetSwapchainTexture(_window, out var swapchainTexture);
        _frameTimes.EndWait();
        if (hasTexture && swapchainTexture != null)
        {
            DrawModel(commandBuffer, swapchainTexture);
        }

        _editor?.Draw(commandBuffer, swapchainTexture);

        commandBuffer.Submit();
        _frameTimes.EndDrawing();
    }

    protected override void OnExit()
    {
        _editor?.Dispose();
        UnloadModel();
        _depthTexture?.Dispose();
        _blendPipeline?.Dispose();
        _pipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window?.Dispose();
    }

    private bool IsMouseOnTools => _editor is { Overlay.IsMouseCaptured: true };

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

    private bool TryLoadModel(string path)
    {
        path = GetModelPath(path);
        var start = Stopwatch.GetTimestamp();
        if (!_device!.LoadModel(path).TryGetValue(out var model))
        {
            return false;
        }

        ShowModel(model, path, Stopwatch.GetElapsedTime(start));
        return true;
    }

    private void LoadModelAsJob(string path)
    {
        _loadModelPath = GetModelPath(path);
        _loadModelStart = Stopwatch.GetTimestamp();
        _loadModelJob = _device!.LoadModelAsJob(_loadModelPath);
        _tools.IsLoadingModel = true;
    }

    private void TakeLoadedModel()
    {
        var modelResult = _loadModelJob.TakeResult();
        _loadModelJob = default;
        _tools.IsLoadingModel = false;
        _tools.HasLoadFailed = modelResult.IsError;
        if (modelResult.TryGetValue(out var model))
        {
            ShowModel(model, _loadModelPath!, Stopwatch.GetElapsedTime(_loadModelStart));
        }
    }

    private void ShowModel(
        GpuModel model,
        string path,
        TimeSpan loadTime)
    {
        UnloadModel();
        _model = model;
        _pose = model.CreatePose();
        _modelInfo = ModelInfo.Create(model, Assets.GetFullPath(path), loadTime);
        _animation = GetAnimation(model);
        if (Path.IsPathRooted(path) && !_outsideModelPaths.Contains(path))
        {
            _outsideModelPaths.Add(path);
        }

        _modelPaths = FindModels();
        CollectGarbage();
        _tools.ResetModel();
        _frameTimes.Reset();
    }

    private void CollectGarbage()
    {
        _memory.Measure();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        _memory.Measure();
    }

    private static GpuModelAnimation? GetAnimation(GpuModel model)
    {
        if (model.TryGetAnimation("Idle", out var idle))
        {
            return idle;
        }

        return model.Animations.Length > 0 ? model.Animations[0] : null;
    }

    private void UnloadModel()
    {
        if (_model.IsLoaded)
        {
            _model.Unload();
        }

        _model = default;
        _pose = default;
    }

    private string GetModelPath(string path)
    {
        var fullPath = Assets.GetFullPath(path);
        if (!File.Exists(fullPath) && File.Exists(path))
        {
            fullPath = Path.GetFullPath(path);
        }

        var relativePath = Path.GetRelativePath(Assets.Directory, fullPath).Replace('\\', '/');
        return relativePath.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relativePath) ? fullPath : relativePath;
    }

    private string[] FindModels()
    {
        return Directory.EnumerateFiles(Assets.Directory, "*.glb", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Assets.Directory, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .Concat(_outsideModelPaths)
            .ToArray();
    }

    private string? GetEditorSettingsPath()
    {
        return settingsPath != null || screenshotPath != null || IsTesting
            ? settingsPath
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Diorama", "Tools.ini");
    }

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
            _tools.Show(_editor.Overlay, _model, _modelPaths, _camera);
            if (_tools.IsOpeningModel && !IsHidden)
            {
                ModelFileDialog.Show(_window);
            }

            if (_tools.ShowPerformance(_frameTimes, _memory, _model, _modelInfo!, _drawnTriangleCount, out var isWaitingForScreen))
            {
                SetWaitingForScreen(isWaitingForScreen);
            }
        }
    }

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
        if (_animation is { } animation)
        {
            _pose.SetAnimation(animation, _time);
        }

        _tools.ApplyMorphTargets(_model, _pose);
        if (!TryUpdateDepthTexture(target.Width, target.Height) || _pose.Upload(commandBuffer).IsError)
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

        GpuGraphicsPipeline? boundPipeline = null;
        for (var pass = 0; pass < 2; pass++)
        {
            var isBlended = pass == 1;
            foreach (ref readonly var part in _model.Parts)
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

                commandBuffer.PushVertexShaderUniformData(new ModelVertexUniforms(viewProjection, Matrix4x4.Identity, (uint)part.FirstJoint, (uint)part.FirstMorphVertex));
                var material = part.Material;
                var baseColor = material.BaseColor;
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

    private (Vector3 Center, float Radius) GetModelSphere()
    {
        var center = (_model.BoundsMin + _model.BoundsMax) / 2;
        var radius = Math.Max(Vector3.Distance(_model.BoundsMin, _model.BoundsMax) / 2, 0.01f);
        return (center, radius);
    }

    private GpuModelLevelOfDetail GetLevelOfDetail(in GpuModelPart part, Vector3 cameraPosition)
    {
        return _tools.IsUsingLevelsOfDetail
            ? part.GetLevelOfDetail(Matrix4x4.Identity, cameraPosition, FieldOfView, _screenHeight)
            : part.GetLevelOfDetail(0);
    }

    private int CountDrawnTriangles()
    {
        var (center, radius) = GetModelSphere();
        var cameraPosition = center + (_camera.Offset * radius);
        var count = 0;
        foreach (ref readonly var part in _model.Parts)
        {
            count += GetLevelOfDetail(part, cameraPosition).IndexCount / 3;
        }

        return count;
    }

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
        return _device.CreateTexture(textureOptions).TryGetValue(out _depthTexture);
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
