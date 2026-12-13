// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Editor;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;

namespace Metropolis;

internal sealed partial class Game(ApplicationOptions options) : Application(options)
{
    private const int DefaultBlocksPerSide = 48;
    private const float NoonHour = 12;
    private const float MidnightHour = 0;
    private const float HoursPerDay = 24;
    private const float PlanetSecondsPerTurn = 120;
    private const int WarmUpFrameCount = 30;

    private const float FarDistance = City.SightDistance;
    private const float NearDistance = 0.5f;
    private const float LookSpeed = 0.004f;
    private const float SteepestPitch = 1.5f;
    private const float FlySpeed = 40;
    private const float FasterWithHeight = 0.02f;
    private const float LowestEye = 2;
    private const float WheelDistance = 12;

    private static readonly Vector3 DaySkyColor = new(0.5f, 0.68f, 0.88f);
    private static readonly Vector3 NightSkyColor = new(0.02f, 0.03f, 0.07f);
    private static readonly Vector3 DayLightFromAround = new(0.55f, 0.65f, 0.8f);
    private static readonly Vector3 NightLightFromAround = new(0.3f, 0.4f, 0.7f);
    private static readonly Vector3 SunColor = new(1, 0.96f, 0.88f);
    private static readonly Vector3 MoonColor = new(0.45f, 0.55f, 0.8f);
    private const float MoonIntensity = 0.4f;
    private const float DayIntensityFromAround = 0.55f;
    private const float NightIntensityFromAround = 0.4f;

    private readonly StepTimes _times = new();
    private readonly Tally _tally = new();
    private Window _window = null!;
    private GpuDevice? _device;
    private BoxRenderer? _boxes;
    private JobList<BoxInstance> _visibleBoxes = null!;
    private int _drawnCount;
    private int _leftOutCount;
    private GameEditor? _editor;
    private GpuTexture? _depthTexture;
    private Entity _camera;
    private Entity _sun;
    private Entity _planet;
    private CityCounts _counts;
    private Vector3 _eye = new(0, 90, 260);
    private float _yaw;
    private float _pitch = -0.3f;
    private bool _isFlyingForward;
    private bool _isFlyingBack;
    private bool _isFlyingLeft;
    private bool _isFlyingRight;
    private bool _isFlyingUp;
    private bool _isFlyingDown;
    private bool _isLooking;
    private int _warmUpFramesLeft;
    private int _measuredFramesLeft;
    private long _allocatedBytesAtUpdateStart;
    private long _garbageBytes;

    public int ExitCode { get; private set; }

    [GameCommand("How many blocks the city has along each side: setting it builds the city again", Minimum = 2, Maximum = 256, Step = 16)]
    private int Blocks
    {
        get => World.GetSingleton<City>().BlocksPerSide;
        set => BuildCity(Math.Clamp(value, 2, 256));
    }

    [GameCommand("The hour of the day, from 0 to 24: the city is busiest at noon, and most of it stands still at midnight", Minimum = 0, Maximum = 24, Step = 1)]
    private float Hour
    {
        get => World.GetSingleton<Daylight>().Hour;
        set => SetHour(Math.Clamp(value, 0, HoursPerDay));
    }

    [GameCommand("How many seconds a day takes, or 0 for a day that stands still", Minimum = 0, Maximum = 3600, Step = 30)]
    private float DayLength { get; set; } = 180;

    [GameCommand("Whether the whole city is the child of one entity that turns", Name = "planet")]
    private bool IsPlanet
    {
        get => _planet != default;
        set => SetPlanet(value);
    }

    protected override void OnStart()
    {
        _visibleBoxes = new JobList<BoxInstance>(Jobs, "Visible boxes");
        using var windowOptions = new WindowOptions { Title = "Metropolis", Width = 1280, Height = 720 };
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

        if (!BoxRenderer.TryCreate(_device, _window, out _boxes))
        {
            ExitWithError("The assets aren't cooked. Cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Metropolis");
            return;
        }

        _camera = World.Create(
            new Transform3D(GetCameraPlacement()),
            new Camera3D(MathF.PI / 3, NearDistance, FarDistance),
            new StringName("Camera"u8));
        _sun = World.Create(new Transform3D(), new DirectionalLight(), new StringName("Sun"u8));
        SetHour(NoonHour);
        World.SetSingleton(default(City));

        if (GameEditor.Create(_device, _window, new GameEditorOptions { IsModelViewerCollapsed = true }).TryGetValue(out _editor))
        {
            _editor.IsShown = false;
            _editor.SelectedEntity = _camera;
        }
    }

    protected override bool OnPreviewEvent(in SDL_Event e)
    {
        return _editor?.HandleEvent(e) == true;
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        SetFlyKey(e.Key, true);
        if (e.IsRepeat)
        {
            return;
        }

        switch (e.Key)
        {
            case KeyboardKey.Escape:
                Exit();
                break;
            case KeyboardKey.P:
                SetPlanet(!IsPlanet);
                break;
            case KeyboardKey.N:
                SetHour(Hour is > 6 and < 18 ? MidnightHour : NoonHour);
                break;
            default:
                break;
        }
    }

    protected override void OnKeyUp(in KeyboardEvent e)
    {
        SetFlyKey(e.Key, false);
    }

    protected override void OnMouseDown(in MouseButtonEvent e)
    {
        _isLooking |= e.MouseButton == MouseButton.Left;
    }

    protected override void OnMouseUp(in MouseButtonEvent e)
    {
        _isLooking &= e.MouseButton != MouseButton.Left;
    }

    protected override void OnMouseMove(in MouseMoveEvent e)
    {
        if (!_isLooking)
        {
            return;
        }

        _yaw -= e.PositionDelta.X * LookSpeed;
        _pitch = Math.Clamp(_pitch - (e.PositionDelta.Y * LookSpeed), -SteepestPitch, SteepestPitch);
    }

    protected override void OnMouseWheel(in MouseWheelEvent e)
    {
        var forward = Vector3.Transform(-Vector3.UnitZ, Matrix4x4.CreateFromYawPitchRoll(_yaw, _pitch, 0));
        MoveEye(forward * e.Amount.Y * WheelDistance);
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        if (Blocks == 0)
        {
            BuildCity(DefaultBlocksPerSide);
        }

        _allocatedBytesAtUpdateStart = GC.GetTotalAllocatedBytes(precise: true);
        var seconds = (float)deltaTime.TotalSeconds;
        if (DayLength > 0)
        {
            SetHour((Hour + (HoursPerDay * seconds / DayLength)) % HoursPerDay);
        }

        Fly(seconds);
        World.Set(_camera, new Transform3D(GetCameraPlacement()));

        var hierarchy = World.Hierarchy;
        _times.BeginFrame();
        Run(new DriveSystem { Hierarchy = hierarchy }, Step.Drive);
        Run(new StartDrivingSystem { Hierarchy = hierarchy }, Step.StartDriving);
        Run(new SpinWheelsSystem { Vehicles = World.GetReadOnlyComponents<Vehicle>() }, Step.SpinWheels);
        Run(new WalkSystem(), Step.Walk);
        Run(new StartWalkingSystem(), Step.StartWalking);
        Run(new SpinPlanetSystem(), Step.SpinPlanet);
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        _times.End(Step.Transforms);
        if (_device == null || _boxes == null)
        {
            return;
        }

        var windowSize = _window.SizeInPixels;
        var cameraPlacement = World.Get<WorldTransform3D>(_camera).Matrix;
        var viewProjection = World.Get<Camera3D>(_camera).GetViewProjection(cameraPlacement, (float)windowSize.Width / windowSize.Height);

        _visibleBoxes.Clear();
        World.Schedule(new DrawBoxesSystem { Visible = _visibleBoxes, Frustum = new Frustum(viewProjection), Eye = cameraPlacement.Translation }).Wait();
        _drawnCount = Math.Min(_visibleBoxes.Count, _boxes.Capacity);
        _leftOutCount = _visibleBoxes.Count - _drawnCount;
        _times.End(Step.Cull);

        _editor?.BeginFrame(deltaTime);
        if (!_device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        GpuTexture? drawnTexture = null;
        var isTextureAcquired = commandBuffer.TryGetSwapchainTexture(_window, out var texture);
        _times.End(Step.WaitForDisplay);
        if (isTextureAcquired && TryUpdateDepthTexture(texture!.Width, texture.Height))
        {
            _boxes.Upload(commandBuffer, _visibleBoxes);
            Draw(commandBuffer, texture, viewProjection, cameraPlacement.Translation);
            drawnTexture = texture;
        }

        _editor?.Draw(commandBuffer, drawnTexture);
        commandBuffer.Submit();
        _times.End(Step.Draw);
        _times.EndFrame();
        _garbageBytes += GC.GetTotalAllocatedBytes(precise: true) - _allocatedBytesAtUpdateStart;
        CountMeasuredFrame();
    }

    protected override void OnExit()
    {
        _editor?.Dispose();
        _visibleBoxes.Dispose();
        _depthTexture?.Dispose();
        _boxes?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window?.Dispose();
    }

    private static float GetDayShare(in Daylight daylight)
    {
        const float duskSunHeight = -0.15f;
        const float daySunHeight = 0.35f;
        return Math.Clamp((daylight.SunHeight - duskSunHeight) / (daySunHeight - duskSunHeight), 0, 1);
    }

    private void Run<TSystem>(in TSystem system, Step step)
        where TSystem : struct, ISystem
    {
        World.Schedule(system).Wait();
        _times.End(step);
    }

    private void BuildCity(int blocksPerSide)
    {
        SetPlanet(false);
        World.Run(new DemolishSystem());

        var city = new City(blocksPerSide);
        World.SetSingleton(city);
        _counts = CityBuilder.Build(World, city, World.GetSingleton<Daylight>());
        if (_boxes?.TryReserve(_counts.Boxes) == false)
        {
            ExitWithError("The GPU has no memory for the city's boxes.");
        }

        _times.Clear();
    }

    private void SetHour(float hour)
    {
        var daylight = new Daylight(hour);
        World.SetSingleton(daylight);

        var dayShare = GetDayShare(daylight);
        var dayAngle = (hour - 6) / HoursPerDay * MathF.Tau;
        var towardSun = Vector3.Normalize(new Vector3(MathF.Cos(dayAngle), MathF.Sin(dayAngle), 0.35f));
        var isSunUp = daylight.SunHeight > 0;
        var towardLight = isSunUp ? towardSun : Vector3.Normalize(new Vector3(-towardSun.X, -towardSun.Y, towardSun.Z));
        var lightColor = isSunUp ? SunColor : MoonColor;
        var heightAboveHorizon = Math.Clamp(MathF.Abs(daylight.SunHeight) * 4, 0, 1);
        var lightIntensity = isSunUp ? heightAboveHorizon : MoonIntensity * heightAboveHorizon;

        World.Set(_sun, new Transform3D(Matrix4x4.CreateWorld(Vector3.Zero, -towardLight, Vector3.UnitY)));
        World.Set(_sun, new DirectionalLight(new Rgba32F(lightColor.X, lightColor.Y, lightColor.Z, 1), lightIntensity));

        var fromSky = Vector3.Lerp(NightLightFromAround, DayLightFromAround, dayShare);
        var fromGround = fromSky * 0.4f;
        World.SetSingleton(new SkyLight(
            new Rgba32F(fromSky.X, fromSky.Y, fromSky.Z, 1),
            new Rgba32F(fromGround.X, fromGround.Y, fromGround.Z, 1),
            float.Lerp(NightIntensityFromAround, DayIntensityFromAround, dayShare)));
    }

    private void SetPlanet(bool isPlanet)
    {
        if (isPlanet == IsPlanet)
        {
            return;
        }

        if (isPlanet)
        {
            _planet = World.Create(
                new Transform3D(),
                new Planet(MathF.Tau / PlanetSecondsPerTurn, Angle: 0),
                new StringName("Planet"u8));
            World.Run(new JoinPlanetSystem { Planet = _planet });
        }
        else
        {
            World.Run(new LeavePlanetSystem { Planet = _planet });
            World.Destroy(_planet);
            _planet = default;
        }
    }

    private void Fly(float seconds)
    {
        var turned = Matrix4x4.CreateRotationY(_yaw);
        var forward = Vector3.Transform(-Vector3.UnitZ, turned);
        var right = Vector3.Transform(Vector3.UnitX, turned);
        var direction =
            (forward * Direction(_isFlyingBack, _isFlyingForward)) +
            (right * Direction(_isFlyingLeft, _isFlyingRight)) +
            (Vector3.UnitY * Direction(_isFlyingDown, _isFlyingUp));
        var speed = FlySpeed * (1 + (_eye.Y * FasterWithHeight));
        MoveEye(direction * speed * seconds);
    }

    private void MoveEye(Vector3 distance)
    {
        var eye = _eye + distance;
        _eye = eye with { Y = MathF.Max(eye.Y, LowestEye) };
    }

    private Matrix4x4 GetCameraPlacement()
    {
        return Matrix4x4.CreateFromYawPitchRoll(_yaw, _pitch, 0) * Matrix4x4.CreateTranslation(_eye);
    }

    private static float Direction(bool isNegative, bool isPositive)
    {
        return (isPositive ? 1 : 0) - (isNegative ? 1 : 0);
    }

    private void SetFlyKey(KeyboardKey key, bool isDown)
    {
        switch (key)
        {
            case KeyboardKey.W or KeyboardKey.Up:
                _isFlyingForward = isDown;
                break;
            case KeyboardKey.S or KeyboardKey.Down:
                _isFlyingBack = isDown;
                break;
            case KeyboardKey.A or KeyboardKey.Left:
                _isFlyingLeft = isDown;
                break;
            case KeyboardKey.D or KeyboardKey.Right:
                _isFlyingRight = isDown;
                break;
            case KeyboardKey.E:
                _isFlyingUp = isDown;
                break;
            case KeyboardKey.Q:
                _isFlyingDown = isDown;
                break;
            default:
                break;
        }
    }

    private void Draw(
        GpuCommandBuffer commandBuffer,
        GpuTexture texture,
        Matrix4x4 viewProjection,
        Vector3 eye)
    {
        var daylight = World.GetSingleton<Daylight>();
        var background = Vector3.Lerp(NightSkyColor, DaySkyColor, GetDayShare(daylight));
        var renderPass = commandBuffer.BeginRenderPass(
            new GpuRenderTargetInfoDepthStencil
            {
                Texture = _depthTexture,
                ClearDepth = 1,
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.DontCare,
                StencilLoadOperation = GpuRenderTargetLoadOperation.DontCare,
                StencilStoreOp = GpuRenderTargetStoreOp.DontCare
            },
            new GpuRenderTargetInfoColor
            {
                Texture = texture,
                ClearColor = new Rgba32F(background.X, background.Y, background.Z, 1),
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store
            });

        var sunPlacement = World.Get<WorldTransform3D>(_sun).Matrix;
        var towardLight = new Vector3(sunPlacement.M31, sunPlacement.M32, sunPlacement.M33);
        var light = World.Get<DirectionalLight>(_sun);
        var skyLight = World.GetSingleton<SkyLight>();
        var uniforms = new BoxUniforms(
            viewProjection,
            new Vector4(towardLight, 0),
            ToVector(light.Color) * light.Intensity,
            ToVector(skyLight.SkyColor) * skyLight.Intensity,
            ToVector(skyLight.GroundColor) * skyLight.Intensity);
        var haze = new HazeUniforms(eye, City.SightDistance, background);
        _boxes!.Draw(renderPass, uniforms, haze);
        renderPass.End();
    }

    private static Vector4 ToVector(Rgba32F color)
    {
        return new Vector4(color.R, color.G, color.B, color.A);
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

    private void CountMeasuredFrame()
    {
        if (_warmUpFramesLeft > 0)
        {
            _warmUpFramesLeft--;
            if (_warmUpFramesLeft == 0)
            {
                _times.Clear();
            }

            return;
        }

        if (_measuredFramesLeft == 0)
        {
            return;
        }

        _measuredFramesLeft--;
        if (_measuredFramesLeft > 0)
        {
            if (_measuredFramesLeft == 1)
            {
                _ = CountPlacedBoxes();
            }

            return;
        }

        var blocks = Blocks;
        var placedCount = CountPlacedBoxes();
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Metropolis: {blocks} by {blocks} blocks, {World.EntityCount:N0} entities, {GetActiveShare():P0} of vehicles and pedestrians moving"));
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Metropolis: {placedCount:N0} of {_counts.Boxes:N0} boxes are in chunks that the last frame placed again, and it drew {_drawnCount:N0}"));
        Console.WriteLine($"Metropolis: milliseconds a frame: {_times.Take()}");
        Exit();
    }

    private float GetActiveShare()
    {
        _tally.Count = 0;
        World.Run(new CountIdleSystem { Tally = _tally });
        var moverCount = _counts.Vehicles + _counts.Pedestrians;
        return moverCount == 0 ? 0 : 1 - ((float)_tally.Count / moverCount);
    }

    private int CountPlacedBoxes()
    {
        _tally.Count = 0;
        World.Run(new CountPlacedSystem { Tally = _tally });
        return _tally.Count;
    }

    [GameCommand("Runs that many frames, then prints how long each step of a frame took, and quits")]
    private void Measure(int frameCount)
    {
        _warmUpFramesLeft = WarmUpFrameCount;
        _measuredFramesLeft = Math.Max(frameCount, 1);
    }

    [DeveloperCommand("Puts the camera at a place, in meters from the middle of the city, looking a way, in radians: to the left of north, and up")]
    private void FlyTo(
        float x,
        float y,
        float z,
        float yaw = 0,
        float pitch = 0)
    {
        _eye = new Vector3(x, MathF.Max(y, LowestEye), z);
        _yaw = yaw;
        _pitch = Math.Clamp(pitch, -SteepestPitch, SteepestPitch);
    }

    [DeveloperCommand("How many entities there are", Name = "entities")]
    private string EntityCount()
    {
        return World.EntityCount.ToString(CultureInfo.InvariantCulture);
    }

    [DeveloperCommand("The share of the vehicles and pedestrians that move, from 0 to 1", Name = "active")]
    private string ActiveShare()
    {
        return GetActiveShare().ToString("0.000", CultureInfo.InvariantCulture);
    }

    [DeveloperCommand("How many boxes are in chunks whose world transforms were worked out again since this was last asked", Name = "placed")]
    private string PlacedCount()
    {
        return CountPlacedBoxes().ToString(CultureInfo.InvariantCulture);
    }

    [DeveloperCommand("How many boxes the last frame drew, and how many it left out because there were too many", Name = "drawn")]
    private string DrawnCount()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_drawnCount} {_leftOutCount}");
    }

    [DeveloperCommand("How many milliseconds each step of a frame took, on average since this was last asked", Name = "times")]
    private string TakeTimes()
    {
        return _times.Take();
    }

    [DeveloperCommand("How many bytes all threads allocated during frames since this was last asked", Name = "garbage")]
    private string TakeGarbageBytes()
    {
        var bytes = _garbageBytes;
        _garbageBytes = 0;
        return bytes.ToString(CultureInfo.InvariantCulture);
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
