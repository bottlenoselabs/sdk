// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.Text;
using JetBrains.Annotations;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

[PublicAPI]
public sealed partial class DeveloperMenu : Disposable
{
    private const float Margin = 16;
    private const float TextSize = 16;
    private const float SmallTextSize = 14;

    private static readonly Rgba32F TextColor = new(0.88f, 0.9f, 0.92f, 1);
    private static readonly Rgba32F DimColor = new(0.58f, 0.62f, 0.66f, 1);
    private static readonly Rgba32F AccentColor = new(0.45f, 0.8f, 1, 1);
    private static readonly Rgba32F WarningColor = new(1, 0.78f, 0.35f, 1);
    private static readonly Rgba32F ErrorColor = new(1, 0.45f, 0.42f, 1);

    private static readonly UIStyle PanelStyle = new()
    {
        TextSize = TextSize,
        TextColor = TextColor,
        Spacing = 6,
        Padding = 12,
        Panel = new UIBoxStyle(new Rgba32F(0.03f, 0.04f, 0.05f, 1)) { BorderColor = new Rgba32F(1, 1, 1, 0.14f), BorderWidth = 1, CornerRadius = 6 },
        Box = new UIBoxStyle(new Rgba32F(1, 1, 1, 0.14f))
    };

    private static readonly UIStyle LineStyle = new()
    {
        TextSize = TextSize,
        TextColor = TextColor,
        Spacing = 0,
        Padding = LinePadding,
        Button = new UIBoxStyle(Rgba32F.Transparent) { CornerRadius = 3 },
        FocusedButton = new UIBoxStyle(AccentColor with { A = 0.16f }) { BorderColor = AccentColor with { A = 0.75f }, BorderWidth = 1, CornerRadius = 3 },
        PressedButton = new UIBoxStyle(AccentColor with { A = 0.32f }) { BorderColor = AccentColor, BorderWidth = 1, CornerRadius = 3 },
        SelectedButton = new UIBoxStyle(Rgba32F.Transparent) { CornerRadius = 3 }
    };

    private static readonly UIBoxStyle LogStyle = new(Rgba32F.Transparent);
    private static readonly UIBoxStyle CaretStyle = new(AccentColor);
    private static readonly UIBoxStyle HiddenCaretStyle = new(Rgba32F.Transparent);

    private readonly Application _application;
    private readonly Window _window;
    private readonly uint _windowId;
    private readonly GpuFont _font;
    private readonly GameUI _ui;
    private readonly DeveloperConsoleLine _line;

    private readonly float _lineHeight;
    private readonly float _smallLineHeight;

    private readonly List<OpenPage> _pages = [new(string.Empty, false)];
    private bool _isTextInputStarted;
    private bool _wasTextInputActive;

    private bool _isTextSwallowed;
    private bool _isLeftStickDown;
    private bool _isRightStickDown;

    private unsafe DeveloperMenu(
        Window window,
        GpuFont font,
        GameUI ui)
    {
        _application = Application.Current;
        _window = window;
        _windowId = SDL_GetWindowID(window.HandleTyped).Data;
        _font = font;
        _ui = ui;
        _line = new DeveloperConsoleLine(_application.Commands);
        using var measure = font.CreateText("Ag");
        measure.Size = TextSize;
        _lineHeight = measure.Height;
        measure.Size = SmallTextSize;
        _smallLineHeight = measure.Height;
        _descriptionText = CreateText(SmallTextSize);
        _lastLineText = CreateText(SmallTextSize);
        _lastOutputText = CreateText(SmallTextSize);
        _keysText = CreateText(SmallTextSize);
        _keysText.SetString(MenuKeys);
    }

    public bool IsOpen { get; private set; }

    public bool IsConsoleOpen => _pages[^1].IsConsole;

    public string Page => _pages[^1].Path;

    public static bool TryCreate(
        GpuDevice device,
        Window window,
        GpuFont font,
        [NotNullWhen(true)] out DeveloperMenu? menu)
    {
        menu = null;

        if (!Commands.IsEnabledDeveloperCommands)
        {
            return false;
        }

        GameUI? ui = null;
        try
        {
            if (!GameUI.TryCreate(device, window, font, out ui))
            {
                return false;
            }

            menu = new DeveloperMenu(window, font, ui);
            ui = null;
            return true;
        }
        finally
        {
            ui?.Dispose();
        }
    }

    public void Open()
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("DeveloperMenu.Open is for a menu that isn't disposed, and this one was disposed.");
            return;
        }

        IsOpen = true;
        FocusPage();
        UpdateTextInput();
    }

    public void OpenConsole(string? line = null)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("DeveloperMenu.OpenConsole is for a menu that isn't disposed, and this one was disposed.");
            return;
        }

        ShowConsole(line);
        IsOpen = true;
        UpdateTextInput();
    }

    public void Close()
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("DeveloperMenu.Close is for a menu that isn't disposed, and this one was disposed.");
            return;
        }

        IsOpen = false;
        UpdateTextInput();
    }

    public bool HandleEvent(in SDL_Event e)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("DeveloperMenu.HandleEvent is for a menu that isn't disposed, and this one was disposed.");
            return false;
        }

        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_KEY_DOWN when e.key.windowID.Data == _windowId:
                return HandleKeyDown(e);
            case SDL_EventType.SDL_EVENT_KEY_UP when IsOpen && !IsConsoleOpen:
                _ui.HandleEvent(e);
                return false;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT when e.text.windowID.Data == _windowId:
                return HandleText(e.text);
            case SDL_EventType.SDL_EVENT_TEXT_EDITING or SDL_EventType.SDL_EVENT_TEXT_EDITING_CANDIDATES:
                return IsOpen && IsConsoleOpen;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
                return HandleGamepadButtonDown(e);
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
                SetStickDown((SDL_GamepadButton)e.gbutton.button, false);
                if (IsOpen && !IsConsoleOpen)
                {
                    _ui.HandleEvent(e);
                }

                return false;
            case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION when IsOpen && !IsConsoleOpen:
                _ui.HandleEvent(e);
                return false;
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION when IsOpen && e.motion.windowID.Data == _windowId:
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN when IsOpen && e.button.windowID.Data == _windowId:
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP when IsOpen && e.button.windowID.Data == _windowId:
                _ui.HandleEvent(e);
                return _ui.IsMouseOverPanel;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL when IsOpen && e.wheel.windowID.Data == _windowId && _ui.IsMouseOverPanel:
                Scroll(e.wheel.y);
                return true;
            default:
                return false;
        }
    }

    public void Draw(
        GpuCommandBuffer commandBuffer,
        GpuTexture? texture,
        TimeSpan deltaTime)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("DeveloperMenu.Draw is for a menu that isn't disposed, and this one was disposed.");
            return;
        }

        _isTextSwallowed = false;
        if (!IsOpen || texture == null)
        {
            return;
        }

        var screenSize = new Vector2(texture.Width, texture.Height);
        var scale = GetScale(screenSize);
        _ui.BeginFrame(deltaTime);
        var area = IsConsoleOpen ? DescribeConsole(screenSize, scale, deltaTime) : DescribeMenu(screenSize, scale);
        if (!_ui.TryUpload(commandBuffer))
        {
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(
            null,
            new GpuRenderTargetInfoColor
            {
                Texture = texture,
                LoadOperation = GpuRenderTargetLoadOperation.Load,
                StoreOp = GpuRenderTargetStoreOp.Store
            });

        renderPass.SetScissorRectangle(ToPixels(area, scale, screenSize));
        _ui.Draw(renderPass);
        renderPass.End();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (!isDisposing)
        {
            return;
        }

        if (_isTextInputStarted && !_wasTextInputActive)
        {
            _window.StopTextInput();
        }

        foreach (var text in _logTexts)
        {
            text?.Dispose();
        }

        _descriptionText.Dispose();
        _keysText.Dispose();
        _lastLineText.Dispose();
        _lastOutputText.Dispose();
        _ui.Dispose();
    }

    private static Rectangle ToPixels(
        RectangleF area,
        float scale,
        Vector2 screenSize)
    {
        var topLeft = Vector2.Max(new Vector2(area.X, area.Y) * scale, Vector2.Zero);
        var bottomRight = Vector2.Min(new Vector2(area.X + area.Width, area.Y + area.Height) * scale, screenSize);
        var size = Vector2.Max(bottomRight - topLeft, Vector2.Zero);
        return new Rectangle((int)topLeft.X, (int)topLeft.Y, (int)MathF.Ceiling(size.X), (int)MathF.Ceiling(size.Y));
    }

    private unsafe float GetScale(Vector2 screenSize)
    {
        var scale = SDL_GetWindowDisplayScale(_window.HandleTyped);
        if (scale <= 0)
        {
            scale = 1;
        }

        return Math.Min(scale, screenSize.X / (MenuWidth + (2 * Margin)));
    }

    private bool HandleKeyDown(in SDL_Event e)
    {
        var key = e.key;
        if (key.scancode == SDL_Scancode.SDL_SCANCODE_GRAVE && !key.repeat)
        {
            Toggle();
            return true;
        }

        if (!IsOpen)
        {
            return false;
        }

        if (IsConsoleOpen)
        {
            HandleConsoleKeyDown(key);
        }
        else
        {
            HandleMenuKeyDown(e);
        }

        return true;
    }

    private unsafe bool HandleText(in SDL_TextInputEvent text)
    {
        if (_isTextSwallowed)
        {
            _isTextSwallowed = false;
            return true;
        }

        if (!IsOpen)
        {
            return false;
        }

        if (IsConsoleOpen)
        {
            _line.Insert(CString.ToString(text.text));
            _caretTime = TimeSpan.Zero;
        }

        return true;
    }

    private bool HandleGamepadButtonDown(in SDL_Event e)
    {
        var button = (SDL_GamepadButton)e.gbutton.button;
        SetStickDown(button, true);
        if (button is SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_STICK or SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_STICK &&
            _isLeftStickDown && _isRightStickDown)
        {
            Toggle();
            return true;
        }

        if (!IsOpen)
        {
            return false;
        }

        if (IsConsoleOpen)
        {
            HandleConsoleGamepadButtonDown(button);
        }
        else
        {
            HandleMenuGamepadButtonDown(e, button);
        }

        return true;
    }

    private void SetStickDown(SDL_GamepadButton button, bool isDown)
    {
        switch (button)
        {
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_STICK:
                _isLeftStickDown = isDown;
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_STICK:
                _isRightStickDown = isDown;
                break;
            default:
                break;
        }
    }

    private void Toggle()
    {
        _isTextSwallowed = true;
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    private void Back()
    {
        if (_pages.Count == 1)
        {
            Close();
            return;
        }

        _pages.RemoveAt(_pages.Count - 1);
        FocusPage();
        UpdateTextInput();
    }

    private void Scroll(float wheel)
    {
        var lines = (int)MathF.Round(wheel * 3);
        if (IsConsoleOpen)
        {
            ScrollConsole(lines);
        }
        else
        {
            ScrollMenu(-lines);
        }
    }

    private void UpdateTextInput()
    {
        var isWanted = IsOpen && IsConsoleOpen;
        if (isWanted == _isTextInputStarted)
        {
            return;
        }

        if (isWanted)
        {
            _wasTextInputActive = _window.IsTextInputActive;
            _isTextInputStarted = _window.TryStartTextInput();
            return;
        }

        if (!_wasTextInputActive)
        {
            _window.StopTextInput();
        }

        _isTextInputStarted = false;
    }

    private GpuText CreateText(float size)
    {
        var text = _font.CreateText();
        text.Size = size;
        return text;
    }

    private sealed class OpenPage(string path, bool isConsole)
    {
        public string Path { get; } = path;

        public bool IsConsole { get; } = isConsole;

        public int FocusedIndex { get; set; }

        public int FirstShownIndex { get; set; }
    }
}
