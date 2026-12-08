// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Text;
using bottlenoselabs.DnaEngine.UI;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;

namespace Outpost;

/// <summary>
///     The game: each frame, it describes its user interface, then draws the room and the user interface over it.
/// </summary>
internal sealed partial class Game(ApplicationOptions options) : Application(options)
{
    private static readonly Rgba32F Background = new(0.03f, 0.035f, 0.045f, 1);

    // Radians for each pixel the mouse moves
    private const float MouseLookSpeed = 0.004f;

    // How far a stick must be pushed to look, so a worn one that doesn't center doesn't turn the camera
    private const float StickDeadZone = 0.2f;

    private readonly Camera _camera = new();
    private readonly Station _station = new();
    private readonly Hologram _hologram = new();
    private readonly PauseMenu _pauseMenu = new();
    private readonly Hud _hud = new();
    private readonly Settings _settings = new();
    private Window _window = null!;
    private GpuDevice? _device;
    private GpuFont? _font;
    private Icons? _icons;
    private Scene? _scene;
    private GameUI? _ui;
    private DeveloperMenu? _developerMenu;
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

    // The text of the button with the focus, for the tests
    private string? _focused;

    /// <summary>
    ///     Gets the process's exit code: 1 if the assets couldn't be loaded.
    /// </summary>
    public int ExitCode { get; private set; }

    // What the developer menu shows as it changes, and the tests in tests/DnaEngine.Testing.Tests ask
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

    [DeveloperCommand("The station's health")]
    private int Health => _station.Health;

    [DeveloperCommand("How many times the station was vented")]
    private int Vents => _station.VentCount;

    [DeveloperCommand("Whether the developer menu is closed, at its console, or at a page, which it says", Name = "developer-menu")]
    private string DeveloperMenuState =>
        _developerMenu is not { IsOpen: true } menu ? "closed" :
        menu.IsConsoleOpen ? "console" :
        menu.Page.Length == 0 ? "first page" :
        menu.Page;

    // To find the speed that feels right, in the developer menu, while the game runs
    [DeveloperCommand("How fast the right stick turns the camera, in radians a second at the stick's edge", Minimum = 0.5, Maximum = 10, Step = 0.5)]
    private float StickLookSpeed { get; set; } = 2.5f;

    protected override void OnStart()
    {
        // Before the commands of the command line run
        Commands.Add(_settings);

        using var windowOptions = new WindowOptions { Title = "Outpost", Width = (int)Hud.DesignWidth, Height = (int)Hud.DesignHeight };
        _window = CreateWindow(windowOptions);
        _device = CreateGpuDevice();
        if (!_device.TryClaimWindow(_window))
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        var windowFormat = _window.Swapchain!.TextureFormat;
        if (!_device.TryLoadFont("Fonts/KenVectorFuture.font", out _font) ||
            !Icons.TryLoad(this, _device, windowFormat, out _icons) ||
            !Scene.TryCreate(_device, _window, out _scene) ||
            !TryLoadCursor(out _cursor))
        {
            ExitWithError("The assets aren't cooked. Cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Outpost");
            return;
        }

        if (!GameUI.TryCreate(_device, _window, _font, out _ui, _device.SupportedDepthStencilTargetFormat))
        {
            ExitWithError("Creating the user interface failed.");
            return;
        }

        // In builds with developer commands: ` opens it
        DeveloperMenu.TryCreate(_device, _window, _font, out _developerMenu);
        Cursor = _cursor;
    }

    // The developer menu first: while it's open, it takes the keys, and the mouse over it
    protected override bool OnPreviewEvent(in SDL_Event e)
    {
        return _developerMenu?.HandleEvent(e) == true;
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

        // The north button opens and closes the hologram, and the shoulder buttons switch its tabs, as Q and E do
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
            _camera.Look(e.PositionDelta * MouseLookSpeed);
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
            // A pointer until it's pressed again, to click anything, such as the terminal's screen from the side
            case KeyboardKey.LeftAlt:
                _isPointing = !_isPointing;
                break;

            // While the hologram is open, Q and E switch its tabs: the mouse turns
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
        // The mouse looks around, also while the hologram is open, and clicks what's in the middle of the screen. Left Alt shows a
        // pointer instead, until it's pressed again, and the pause menu and the developer menu have one
        var isDeveloperMenuOpen = _developerMenu?.IsOpen == true;
        var isMouseLooking = !_pauseMenu.IsOpen && !_isPointing && !isDeveloperMenuOpen;
        if (_window.IsRelativeMouseMode != isMouseLooking)
        {
            _window.TrySetRelativeMouseMode(isMouseLooking);
        }

        // The pause menu stops the game; the hologram, which is part of it, doesn't
        if (_pauseMenu.IsOpen)
        {
            return;
        }

        _station.Update(deltaTime);

        var turnDirection = Direction(_isTurningLeft, _isTurningRight);
        var walkDirection = new Vector2(Direction(_isWalkingLeft, _isWalkingRight), Direction(_isWalkingBack, _isWalkingForward));
        if (!_hologram.IsOpen)
        {
            _camera.Turn(turnDirection, deltaTime);
        }

        if (_rightStick.Length() > StickDeadZone && !isDeveloperMenuOpen)
        {
            _camera.Look(_rightStick * StickLookSpeed * (float)deltaTime.TotalSeconds);
        }

        _camera.Walk(walkDirection, deltaTime);
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _ui == null || _scene == null || _icons == null)
        {
            return;
        }

        var screenSize = new Vector2(_window.SizeInPixels.Width, _window.SizeInPixels.Height);
        var view = _camera.View;
        var viewProjection = view * Camera.CreateProjection(screenSize.X / screenSize.Y);
        DescribeUserInterface(deltaTime, view, viewProjection, screenSize);

        var commandBuffer = _device.GetCommandBuffer();
        if (commandBuffer.TryGetSwapchainTexture(_window, out var texture) &&
            TryUpdateDepthTexture(texture.Width, texture.Height) &&
            _ui.TryUpload(commandBuffer))
        {
            Draw(commandBuffer, texture, viewProjection);
            _developerMenu?.Draw(commandBuffer, texture, deltaTime);
        }

        commandBuffer.Submit();
    }

    protected override void OnExit()
    {
        Cursor = null;
        _cursor?.Dispose();
        _depthTexture?.Dispose();
        _developerMenu?.Dispose();
        _ui?.Dispose();
        _scene?.Dispose();
        _icons?.Dispose();
        _font?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window.Dispose();
    }

    // The user interface is described again each frame, as the game is now
    private void DescribeUserInterface(
        TimeSpan deltaTime,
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
        Terminal.Describe(ui, _station, _camera.Position, viewProjection, ref _focused);
        // While the hologram is open, the player looks at it, and the markers would only be in the way
        if (!_hologram.IsOpen)
        {
            Markers.Describe(ui, _camera.Position, view, viewProjection, screenSize);
        }

        // Under the HUD, so it's always readable
        ScreenEffects.Describe(ui, _station, _settings, screenSize);
        _hud.Describe(ui, _station, _settings, _icons!, screenSize, _pauseMenu.IsOpen ? TimeSpan.Zero : deltaTime);
        var isMouseLooking = _window.IsRelativeMouseMode || _pauseMenu.IsOpen;
        _hologram.Describe(ui, _station, _icons!, _camera, viewProjection, isMouseLooking, deltaTime, ref _focused);
        if (_pauseMenu.Describe(ui, _settings, screenSize, ref _focused))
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
        _scene!.Draw(renderPass, viewProjection);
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
        return _device.TryCreateTexture(textureOptions, out _depthTexture);
    }

    // Escape, or a gamepad's east button: closes what's open, or pauses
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

    // The cursor of the hologram's colors, which the operating system draws. It shows when the mouse doesn't look around: while Left Alt
    // is held, and in the hologram and the pause menu
    private bool TryLoadCursor([NotNullWhen(true)] out Cursor? cursor)
    {
        cursor = null;
        if (!FileSystem.TryLoadImage(Assets.GetFullPath("Cursors/Pointer.png"), out var image))
        {
            return false;
        }

        using (image)
        {
            // For displays at 200%, such as Retina ones
            if (!FileSystem.TryLoadImage(Assets.GetFullPath("Cursors/Pointer@2x.png"), out var largerImage))
            {
                return false;
            }

            using (largerImage)
            {
                // The dart's tip
                return Cursor.TryCreate(image, 2, 2, out cursor, largerImage);
            }
        }
    }

    [DeveloperCommand("Hurts the station, and says its health", Minimum = 0)]
    private int Hurt(int damage)
    {
        _station.Hurt(damage);
        return _station.Health;
    }

    [DeveloperCommand("Which way the player looks: the yaw and the pitch, in radians")]
    private string Look()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_camera.Yaw} {_camera.Pitch}");
    }

    [DeveloperCommand("Where the player is on the floor, from the side and from the front", Name = "position")]
    private string FloorPosition()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_camera.Position.X} {_camera.Position.Z}");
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
