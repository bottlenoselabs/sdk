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

    // Radians for each pixel the mouse moves, and each second at a stick's edge
    private const float MouseLookSpeed = 0.004f;
    private const float StickLookSpeed = 2.5f;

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

    protected override void OnStart()
    {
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

        Cursor = _cursor;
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
        // pointer instead, until it's pressed again, and the pause menu has one
        var isMouseLooking = !_pauseMenu.IsOpen && !_isPointing;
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

        if (_rightStick.Length() > StickDeadZone)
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
        }

        commandBuffer.Submit();
    }

    // For the tests in tests/DnaEngine.Testing.Tests
    protected override string? OnTestCommand(string name, string argument)
    {
        return name switch
        {
            "focused" => _focused ?? "none",
            "hologram" => _hologram.IsOpen ? "open" : "closed",
            "hologram-yaw" => _hologram.Yaw.ToString(CultureInfo.InvariantCulture),
            "pause" => _pauseMenu.IsOpen ? "open" : "closed",
            "cursor" => Cursor == _cursor && _cursor != null ? "pointer" : "usual",
            "look" => string.Create(CultureInfo.InvariantCulture, $"{_camera.Yaw} {_camera.Pitch}"),
            "hurt" => Hurt(argument),
            "position" => string.Create(CultureInfo.InvariantCulture, $"{_camera.Position.X} {_camera.Position.Z}"),
            "health" => _station.Health.ToString(CultureInfo.InvariantCulture),
            "vents" => _station.VentCount.ToString(CultureInfo.InvariantCulture),
            "vent-button" => _ui != null && _ui.TryGetButtonCenterInWindow(Terminal.Panel, 1, out var position)
                ? string.Create(CultureInfo.InvariantCulture, $"{position.X} {position.Y}")
                : "none",
            "allocated" => GC.GetTotalAllocatedBytes(true).ToString(CultureInfo.InvariantCulture),
            _ => null
        };
    }

    protected override void OnExit()
    {
        Cursor = null;
        _cursor?.Dispose();
        _depthTexture?.Dispose();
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

    private string Hurt(string damage)
    {
        _station.Hurt(int.Parse(damage, CultureInfo.InvariantCulture));
        return _station.Health.ToString(CultureInfo.InvariantCulture);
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
