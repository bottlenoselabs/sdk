// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Editor;
using bottlenoselabs.DnaEngine.Text;
using bottlenoselabs.DnaEngine.UI;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;

namespace Outpost;

internal sealed partial class Game(ApplicationOptions options) : Application(options)
{
    private static readonly Rgba32F Background = new(0.03f, 0.035f, 0.045f, 1);

    private const float MouseLookSpeed = 0.004f;

    private const float StickDeadZone = 0.2f;

    private readonly Character _character = new();
    private readonly Hologram _hologram = new();
    private readonly PauseMenu _pauseMenu = new();
    private readonly Hud _hud = new();
    private readonly ScreenEffects _screenEffects = new();
    private readonly Settings _settings = new();
    private Window _window = null!;
    private GpuDevice? _device;
    private GpuFont? _font;
    private Icons? _icons;
    private BlockRenderer? _blocks;
    private GameUI? _ui;
    private DeveloperMenu? _developerMenu;
    private GameEditor? _editor;
    private GpuTexture? _depthTexture;
    private Cursor? _cursor;
    private bool _isTurningLeft;
    private bool _isTurningRight;
    private bool _isWalkingForward;
    private bool _isWalkingBack;
    private bool _isWalkingLeft;
    private bool _isWalkingRight;
    private Vector2 _rightStick;
    private bool _isPointing;
    private Entity _player;
    private Entity _head;
    private Entity _terminal;
    private Entity _crate;
    private Entity _reactor;

    private string? _focused;

    public int ExitCode { get; private set; }

    [DeveloperCommand("The text of the button with the focus, or none")]
    private string Focused => _focused ?? "none";

    [DeveloperCommand("Whether the hologram is open or closed", Name = "hologram")]
    private string HologramState => _hologram.IsOpen ? "open" : "closed";

    [DeveloperCommand("Which way the hologram is from the player, in radians to the right")]
    private float HologramYaw => _hologram.Yaw;

    [DeveloperCommand("Whether the pause menu is open or closed", Name = "pause")]
    private string PauseState => _pauseMenu.IsOpen ? "open" : "closed";

    [DeveloperCommand("Whether the cursor is the game's pointer or the usual one", Name = "cursor")]
    private string CursorState => Cursor == _cursor && _cursor != null ? "pointer" : "usual";

    [DeveloperCommand("The player's health")]
    private int Health => World.Get<Health>(_player).Value;

    [DeveloperCommand("How many times the reactor was vented")]
    private int Vents => World.Get<Reactor>(_reactor).VentCount;

    [DeveloperCommand("Whether the developer menu is closed, at its console, or at a page, which it says", Name = "developer-menu")]
    private string DeveloperMenuState =>
        _developerMenu is not { IsOpen: true } menu ? "closed" :
        menu.IsConsoleOpen ? "console" :
        menu.Page.Length == 0 ? "first page" :
        menu.Page;

    [DeveloperCommand("How fast the right stick turns the camera, in radians a second at the stick's edge", Minimum = 0.5, Maximum = 10, Step = 0.5)]
    private float StickLookSpeed { get; set; } = 2.5f;

    protected override void OnStart()
    {
        Commands.Add(_settings);
        CreateEntities();

        using var windowOptions = new WindowOptions { Title = "Outpost", Width = (int)Hud.DesignWidth, Height = (int)Hud.DesignHeight };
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

        var windowFormat = _window.Swapchain!.TextureFormat;
        if (!_device.LoadFont("Fonts/KenVectorFuture.font").TryGetValue(out _font) ||
            !Icons.TryLoad(this, _device, windowFormat, out _icons) ||
            !BlockRenderer.TryCreate(_device, _window, out _blocks) ||
            !TryLoadCursor(out _cursor))
        {
            ExitWithError("The assets aren't cooked. Cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Outpost");
            return;
        }

        if (!GameUI.Create(_device, _window, _font, _device.SupportedDepthStencilTargetFormat).TryGetValue(out _ui))
        {
            ExitWithError("Creating the user interface failed.");
            return;
        }

        _ = DeveloperMenu.Create(_device, _window, _font).TryGetValue(out _developerMenu);
        if (GameEditor.Create(_device, _window, new GameEditorOptions { IsModelViewerCollapsed = true }).TryGetValue(out _editor))
        {
            _editor.IsShown = false;
            _editor.SelectedEntity = _player;
        }

        Cursor = _cursor;
    }

    protected override bool OnPreviewEvent(in SDL_Event e)
    {
        return _editor?.HandleEvent(e) == true || _developerMenu?.HandleEvent(e) == true;
    }

    protected override void OnEvent(in SDL_Event e)
    {
        if (_ui == null)
        {
            return;
        }

        _ui.HandleEvent(e);
        if ((SDL_EventType)e.type != SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN || _pauseMenu.IsOpen)
        {
            return;
        }

        switch ((SDL_GamepadButton)e.gbutton.button)
        {
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH:
                _hologram.Toggle(_ui);
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER or SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER when _hologram.IsOpen:
                _hologram.ShowNextTab(_ui);
                break;
            default:
                break;
        }
    }

    protected override void OnMouseMove(in MouseMoveEvent e)
    {
        if (_window.IsRelativeMouseMode)
        {
            Look(e.PositionDelta * MouseLookSpeed);
        }
    }

    protected override void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
        switch (e.Axis)
        {
            case GamepadAxis.RightX:
                _rightStick.X = e.Value;
                break;
            case GamepadAxis.RightY:
                _rightStick.Y = e.Value;
                break;
            default:
                break;
        }
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.IsRepeat)
        {
            return;
        }

        switch (e.Key)
        {
            case KeyboardKey.Tab when _ui != null && !_pauseMenu.IsOpen:
                _hologram.Toggle(_ui);
                break;
            case KeyboardKey.LeftAlt:
                _isPointing = !_isPointing;
                break;

            case KeyboardKey.Q or KeyboardKey.E when _ui != null && _hologram.IsOpen && !_pauseMenu.IsOpen:
                _hologram.ShowNextTab(_ui);
                break;
            case KeyboardKey.Q or KeyboardKey.E or KeyboardKey.W or KeyboardKey.A or KeyboardKey.S or KeyboardKey.D:
                SetMoveKey(e.Key, true);
                break;
            default:
                break;
        }
    }

    protected override void OnKeyUp(in KeyboardEvent e)
    {
        SetMoveKey(e.Key, false);
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        var isDeveloperMenuOpen = _developerMenu?.IsOpen == true;
        var isMouseLooking = !_pauseMenu.IsOpen && !_isPointing && !isDeveloperMenuOpen && _editor is not { IsShown: true };
        if (_window.IsRelativeMouseMode != isMouseLooking)
        {
            _ = _window.SetRelativeMouseMode(isMouseLooking);
        }

        if (_pauseMenu.IsOpen)
        {
            World.SetSingleton(new FrameTime(TimeSpan.Zero));
            return;
        }

        ref var player = ref World.GetRef<Player>(_player);
        player.TurnDirection = _hologram.IsOpen ? 0 : Direction(_isTurningLeft, _isTurningRight);
        player.WalkDirection = new Vector2(Direction(_isWalkingLeft, _isWalkingRight), Direction(_isWalkingBack, _isWalkingForward));
        if (_rightStick.Length() > StickDeadZone && !isDeveloperMenuOpen)
        {
            Look(_rightStick * StickLookSpeed * (float)deltaTime.TotalSeconds);
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _ui == null || _blocks == null || _icons == null)
        {
            return;
        }

        var screenSize = new Vector2(_window.SizeInPixels.Width, _window.SizeInPixels.Height);
        var eye = World.Get<WorldTransform3D>(_head).Matrix;
        _ = Matrix4x4.Invert(eye, out var view);
        var viewProjection = World.Get<Camera3D>(_head).GetViewProjection(eye, screenSize.X / screenSize.Y);
        DescribeUserInterface(deltaTime, eye.Translation, view, viewProjection, screenSize);
        _editor?.BeginFrame(deltaTime);

        if (!_device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        GpuTexture? drawnTexture = null;
        if (commandBuffer.TryGetSwapchainTexture(_window, out var texture) &&
            TryUpdateDepthTexture(texture.Width, texture.Height) &&
            !_ui.Upload(commandBuffer).IsError)
        {
            Draw(commandBuffer, texture, viewProjection);
            _developerMenu?.Draw(commandBuffer, texture, deltaTime);
            drawnTexture = texture;
        }

        _editor?.Draw(commandBuffer, drawnTexture);
        commandBuffer.Submit();
    }

    protected override void OnExit()
    {
        Cursor = null;
        _editor?.Dispose();
        _cursor?.Dispose();
        _depthTexture?.Dispose();
        _developerMenu?.Dispose();
        _ui?.Dispose();
        _blocks?.Dispose();
        _icons?.Dispose();
        _font?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window?.Dispose();
    }

    private void DescribeUserInterface(
        TimeSpan deltaTime,
        Vector3 eyePosition,
        Matrix4x4 view,
        Matrix4x4 viewProjection,
        Vector2 screenSize)
    {
        var ui = _ui!;
        ui.BeginFrame(deltaTime);
        if (ui.IsCancelPressed)
        {
            GoBack();
        }

        _focused = null;
        ref var health = ref World.GetRef<Health>(_player);
        ref var reactor = ref World.GetRef<Reactor>(_reactor);
        Terminal.Describe(ui, ref reactor, World.Get<WorldTransform3D>(_terminal).Matrix, eyePosition, viewProjection, ref _focused);
        if (!_hologram.IsOpen)
        {
            var cratePosition = World.Get<WorldTransform3D>(_crate).Matrix.Translation;
            var reactorPosition = World.Get<WorldTransform3D>(_reactor).Matrix.Translation;
            Markers.Describe(ui, cratePosition, reactorPosition, eyePosition, view, viewProjection, screenSize);
        }

        var gameDeltaTime = _pauseMenu.IsOpen ? TimeSpan.Zero : deltaTime;
        _screenEffects.Describe(ui, health, _settings, screenSize, gameDeltaTime);
        _hud.Describe(ui, health, World.Get<Ammo>(_player), reactor, _settings, _icons!, screenSize, gameDeltaTime);
        var isMouseLooking = _window.IsRelativeMouseMode || _pauseMenu.IsOpen;
        var yaw = World.Get<Player>(_player).Yaw;
        _hologram.Describe(ui, _character, ref health, _icons!, eyePosition, yaw, viewProjection, isMouseLooking, deltaTime, ref _focused);
        if (_pauseMenu.Describe(ui, _settings, Translations, screenSize, ref _focused))
        {
            Exit();
        }
    }

    private void Draw(
        GpuCommandBuffer commandBuffer,
        GpuTexture texture,
        Matrix4x4 viewProjection)
    {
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
                ClearColor = Background,
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store
            });
        _blocks!.Draw(renderPass, World, viewProjection);
        _ui!.Draw(renderPass);
        renderPass.End();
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

    private void GoBack()
    {
        if (_pauseMenu.IsOpen)
        {
            _pauseMenu.Close();
        }
        else if (_hologram.IsOpen)
        {
            _hologram.Close();
        }
        else
        {
            _pauseMenu.Open(_ui!);
        }
    }

    private bool TryLoadCursor([NotNullWhen(true)] out Cursor? cursor)
    {
        cursor = null;
        if (!FileSystem.LoadImage(Assets.GetFullPath("Cursors/Pointer.png")).TryGetValue(out var image))
        {
            return false;
        }

        using (image)
        {
            if (!FileSystem.LoadImage(Assets.GetFullPath("Cursors/Pointer@2x.png")).TryGetValue(out var largerImage))
            {
                return false;
            }

            using (largerImage)
            {
                return Cursor.Create(image, 2, 2, largerImage).TryGetValue(out cursor);
            }
        }
    }

    [DeveloperCommand("Hurts the player, and says their health", Minimum = 0)]
    private int Hurt(int damage)
    {
        ref var health = ref World.GetRef<Health>(_player);
        health.Hurt(damage);
        return health.Value;
    }

    [DeveloperCommand("Which way the player looks: the yaw and the pitch, in radians", Name = "look")]
    private string LookDirection()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{World.Get<Player>(_player).Yaw} {World.Get<Head>(_head).Pitch}");
    }

    [DeveloperCommand("Where the player is on the floor, from the side and from the front", Name = "position")]
    private string FloorPosition()
    {
        var position = World.Get<WorldTransform3D>(_player).Matrix.Translation;
        return string.Create(CultureInfo.InvariantCulture, $"{position.X} {position.Z}");
    }

    [DeveloperCommand("Where the terminal's vent button is in the window, or none")]
    private string VentButton()
    {
        return _ui != null && _ui.TryGetButtonCenterInWindow(Terminal.Panel, 1, out var position)
            ? string.Create(CultureInfo.InvariantCulture, $"{position.X} {position.Y}")
            : "none";
    }

    [DeveloperCommand("How much memory the process has allocated, in bytes")]
    private static long Allocated()
    {
        return GC.GetTotalAllocatedBytes(true);
    }

    private void CreateEntities()
    {
        Room.CreateWalls(World);
        _terminal = Room.CreateTerminal(World);
        _crate = Room.CreateCrates(World);
        _reactor = Room.CreateReactor(World, new Reactor(Temperature: 1040, VentCount: 0));

        _player = World.Create(
            new Transform3D(Matrix4x4.CreateTranslation(Player.StartPosition)),
            new Player(Yaw: 0, WalkDirection: Vector2.Zero, TurnDirection: 0),
            new Health(64),
            new Ammo(Loaded: 30, Reserve: 120));
        World.Set(_player, new RadiationExposure(_reactor, RadiationExposure.Interval));
        World.Set(_player, new StringName("Player"u8));
        _head = World.Create(new Transform3D(), new Head(Head.StartPitch), new Camera3D(MathF.PI / 3, 0.05f, 100), new StringName("Head"u8));
        World.SetParent(_head, _player);

        World.AddSystem(new MovePlayerSystem());
        World.AddSystem(new TiltHeadSystem());
        World.AddSystem(new HeatReactorSystem());
        World.AddSystem(new IrradiateSystem { Reactors = World.GetReadOnlyComponents<Reactor>() });
    }

    private void Look(Vector2 turn)
    {
        World.GetRef<Player>(_player).Yaw += turn.X;
        World.GetRef<Head>(_head).Tilt(turn.Y);
    }

    private static float Direction(bool isNegative, bool isPositive)
    {
        return (isPositive ? 1 : 0) - (isNegative ? 1 : 0);
    }

    private void SetMoveKey(KeyboardKey key, bool isDown)
    {
        switch (key)
        {
            case KeyboardKey.Q:
                _isTurningLeft = isDown;
                break;
            case KeyboardKey.E:
                _isTurningRight = isDown;
                break;
            case KeyboardKey.W:
                _isWalkingForward = isDown;
                break;
            case KeyboardKey.S:
                _isWalkingBack = isDown;
                break;
            case KeyboardKey.A:
                _isWalkingLeft = isDown;
                break;
            case KeyboardKey.D:
                _isWalkingRight = isDown;
                break;
            default:
                break;
        }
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
