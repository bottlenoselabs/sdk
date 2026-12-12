// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Unicode;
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
    private const float SunIntensity = 1.6f;

    private static readonly Rgba32F SunColor = new(1, 0.9375f, 0.8125f, 1);
    private static readonly Vector3 DirectionToSun = Vector3.Normalize(new Vector3(0.5f, 0.8f, 0.6f));

    private readonly Tools _tools = new();
    private readonly FrameTimes _frameTimes = new();
    private readonly MemoryHistory _memory = new();
    private readonly ArcballCamera _arcball = new();
    private readonly List<string> _outsideModelPaths = [];
    private string[] _modelPaths = [];
    private Window _window = null!;
    private GpuDevice? _device;
    private ModelRenderer? _models;
    private GpuTexture? _depthTexture;
    private GpuModel _model;
    private Entity _modelEntity;
    private Entity _camera;
    private Entity _sun;
    private LoadJob<GpuModel> _loadModelJob;
    private string? _loadModelPath;
    private long _loadModelStart;
    private ModelInfo? _modelInfo;
    private GameEditor? _editor;
    private int _drawnTriangleCount;
    private int _drawnPartCount;

    public int ExitCode { get; private set; }

    [DeveloperCommand("The path of the model")]
    private string? Model => _model.IsLoaded ? _model.AssetPath : null;

    [DeveloperCommand("How bright the sun is", Name = "sun", Minimum = 0, Maximum = 5, Step = 0.1)]
    private float SunBrightness
    {
        get => World.Get<DirectionalLight>(_sun).Intensity;
        set => World.Set(_sun, World.Get<DirectionalLight>(_sun) with { Intensity = value });
    }

    [DeveloperCommand("How many vertices the model has")]
    private int? Vertices => _modelInfo?.VertexCount;

    [DeveloperCommand("How many triangles the model has")]
    private int? Triangles => _modelInfo?.TriangleCount;

    [DeveloperCommand("How many triangles were drawn in the last frame", Name = "drawn")]
    private int DrawnTriangles => _drawnTriangleCount;

    [DeveloperCommand("How many parts of the model were drawn in the last frame", Name = "drawn-parts")]
    private int DrawnParts => _drawnPartCount;

    [DeveloperCommand("Whether the parts that the camera can't see are skipped", Name = "culling")]
    private bool IsCulling
    {
        get => _tools.IsCulling;
        set => _tools.IsCulling = value;
    }

    [DeveloperCommand("How far the animation is, in seconds")]
    private double Time => World.TryGet<Animator>(_modelEntity, out var animator) ? animator.Time.TotalSeconds : 0;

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

        var modelsResult = ModelRenderer.Create(_device, _window.Swapchain!.TextureFormat, _device.SupportedDepthStencilTargetFormat);
        if (!modelsResult.TryGetValue(out _models))
        {
            ExitWithError(modelsResult.Error.Message);
            return;
        }

        _camera = World.Create(new Transform3D(), new Camera3D(), new Name("Camera"));
        var sunWorld = Matrix4x4.CreateWorld(Vector3.Zero, -DirectionToSun, Vector3.UnitY);
        _sun = World.Create(new Transform3D(sunWorld), new DirectionalLight(SunColor, SunIntensity), new Name("Sun"));
        World.AddSystem(new AnimateSystem());
        if (!TryLoadModel(modelPath))
        {
            ExitWithError($"The model {modelPath} couldn't be loaded. Cook it with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Diorama");
            return;
        }

        if (screenshotPath != null && !isShowingTools)
        {
            return;
        }

        var editorOptions = new GameEditorOptions
        {
            SettingsPath = GetEditorSettingsPath(),
            IsModelViewerCollapsed = true,
            IsEntitiesCollapsed = true,
            IsFrameCaptureCollapsed = true
        };
        if (GameEditor.Create(_device, _window, editorOptions).TryGetValue(out _editor))
        {
            _editor.IsShown = isShowingTools;
            _editor.SelectedEntity = _modelEntity;
        }
    }

    protected override bool OnPreviewEvent(in Interop.SDL_Event e)
    {
        return _editor?.HandleEvent(e) == true;
    }

    protected override void OnEvent(in Interop.SDL_Event e)
    {
        switch ((Interop.SDL_EventType)e.type)
        {
            case Interop.SDL_EventType.SDL_EVENT_DROP_FILE:
                _tools.ChosenModelPath = CString.ToString(e.drop.data);
                break;

            case Interop.SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                _arcball.ZoomIn(e.wheel.y);
                break;
        }
    }

    protected override void OnMouseDown(in MouseButtonEvent e)
    {
        if (e.MouseButton == MouseButton.Left && e.Window == _window)
        {
            _arcball.BeginDrag(e.Position, _window.Size);
        }
    }

    protected override void OnMouseMove(in MouseMoveEvent e)
    {
        if (e.Window == _window)
        {
            _arcball.Drag(e.Position, _window.Size);
        }
    }

    protected override void OnMouseUp(in MouseButtonEvent e)
    {
        if (e.MouseButton == MouseButton.Left)
        {
            _arcball.EndDrag();
        }
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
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
            SetAnimator();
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
        if (World.Has<Animator>(_modelEntity))
        {
            World.GetRef<Animator>(_modelEntity).Speed = _tools.AnimationSpeed;
        }

        UpdateCamera();
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _models == null || !_model.IsLoaded)
        {
            return;
        }

        _frameTimes.BeginFrame();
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
        _models?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window?.Dispose();
    }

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
        return string.Create(CultureInfo.InvariantCulture, $"{_arcball.Offset.X:F3} {_arcball.Offset.Y:F3} {_arcball.Offset.Z:F3}");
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
        _modelEntity = World.Create(new Transform3D(), model, model.CreatePose(), GetModelName(path));
        if (_editor != null && !World.IsAlive(_editor.SelectedEntity))
        {
            _editor.SelectedEntity = _modelEntity;
        }

        SetAnimator();
        _modelInfo = ModelInfo.Create(model, Assets.GetFullPath(path), loadTime);
        if (Path.IsPathRooted(path) && !_outsideModelPaths.Contains(path))
        {
            _outsideModelPaths.Add(path);
        }

        _modelPaths = FindModels();
        CollectGarbage();
        _tools.ResetModel();
        _frameTimes.Reset();
    }

    private static Name GetModelName(string path)
    {
        Span<byte> name = stackalloc byte[Name.MaximumLength];
        _ = Utf8.FromUtf16(Path.GetFileNameWithoutExtension(path.AsSpan()), name, out _, out var length);
        return new Name(name[..length]);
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

    private void SetAnimator()
    {
        if (GetAnimation(_model) is not { } animation)
        {
            World.Remove<Animator>(_modelEntity);
            return;
        }

        var time = World.TryGet<Animator>(_modelEntity, out var animator) ? animator.Time : TimeSpan.Zero;
        World.Set(_modelEntity, new Animator(animation, time, _tools.AnimationSpeed));
    }

    private void UnloadModel()
    {
        if (World.IsAlive(_modelEntity))
        {
            World.Destroy(_modelEntity);
        }

        if (_model.IsLoaded)
        {
            _model.Unload();
        }

        _modelEntity = default;
        _model = default;
    }

    private void UpdateCamera()
    {
        if (!_model.IsLoaded)
        {
            return;
        }

        var (center, radius) = GetModelSphere();
        World.Set(_camera, new Transform3D(_arcball.GetWorld(center, radius)));
        World.Set(_camera, new Camera3D(FieldOfView, radius * 0.02f, radius * 20));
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

    private void ShowTools(TimeSpan deltaTime)
    {
        _editor?.BeginFrame(deltaTime);
        if (_editor is { IsShown: true })
        {
            _tools.Show(_editor.Overlay, _model, _modelPaths, _arcball);
            if (_tools.IsOpeningModel && !IsHidden)
            {
                ModelFileDialog.Show(_window);
            }

            if (_tools.ShowPerformance(_frameTimes, _memory, _modelInfo!, _drawnPartCount, _drawnTriangleCount, out var isWaitingForScreen))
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
        _tools.ApplyMorphTargets(_model, World.Get<GpuModelPose>(_modelEntity));
        _models!.IsUsingLevelsOfDetail = _tools.IsUsingLevelsOfDetail;
        _models.IsCulling = _tools.IsCulling;
        _models.Add(World);
        if (!TryUpdateDepthTexture(target.Width, target.Height) || _models.Upload(commandBuffer).IsError)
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

        _models.Draw(renderPass, target, World.Get<Camera3D>(_camera), World.Get<WorldTransform3D>(_camera).Matrix);
        renderPass.End();
        _drawnTriangleCount = _models.DrawnTriangleCount;
        _drawnPartCount = _models.DrawnPartCount;
    }

    private (Vector3 Center, float Radius) GetModelSphere()
    {
        var center = (_model.BoundsMin + _model.BoundsMax) / 2;
        var radius = Math.Max(Vector3.Distance(_model.BoundsMin, _model.BoundsMax) / 2, 0.01f);
        return (center, radius);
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
