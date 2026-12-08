// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.Text;
using JetBrains.Annotations;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     The developer menu: over the game while it runs, for whoever makes it or play tests it. Its pages have the game's commands, in the
///     pages that <see cref="Command.Menu" /> says: actions to run, variables to turn on and off or change, and values that change as the
///     game does. Its console has what the game logged, and runs any command that's typed, with Tab to complete it. The key under Escape,
///     <c>`</c>, or a gamepad's two sticks pressed in together, open and close it.
/// </summary>
/// <remarks>
///     <para>
///         It's only in builds with developer commands, <see cref="Commands.IsEnabledDeveloperCommands" />: in others,
///         <see cref="TryCreate" /> returns <c>false</c>, and NativeAOT leaves it out. It changes a variable with its command, as if it was
///         typed, so that the change is logged, and a recording of the input replays it.
///     </para>
///     <para>
///         Give it each event first, from <c>Application.OnPreviewEvent</c>: while it's open, it takes the keys, and the mouse over it. A
///         game whose mouse looks around, in relative mouse mode, has to leave that mode while it's open, so that the mouse can point at it.
///         Draw it each frame after the game. It makes no garbage in a frame.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     // Once, after the device claims the window
///     DeveloperMenu.TryCreate(device, window, font, out _developerMenu);
///
///     protected override bool OnPreviewEvent(in SDL_Event e)
///     {
///         return _developerMenu?.HandleEvent(e) == true;
///     }
///
///     // Each frame, after the game's render pass
///     _developerMenu?.Draw(commandBuffer, swapchainTexture, deltaTime);
///     </code>
/// </example>
[PublicAPI]
public sealed partial class DeveloperMenu : Disposable
{
    // Units are points: pixels at 100%, so the menu is as large on any display
    private const float Margin = 16;
    private const float TextSize = 16;
    private const float SmallTextSize = 14;

    private static readonly Rgba32F TextColor = new(0.88f, 0.9f, 0.92f, 1);
    private static readonly Rgba32F DimColor = new(0.58f, 0.62f, 0.66f, 1);
    private static readonly Rgba32F AccentColor = new(0.45f, 0.8f, 1, 1);
    private static readonly Rgba32F WarningColor = new(1, 0.78f, 0.35f, 1);
    private static readonly Rgba32F ErrorColor = new(1, 0.45f, 0.42f, 1);

    // The styles are all here, since static fields are set in the order of a file, but not of the files of a class
    private static readonly UIStyle PanelStyle = new()
    {
        TextSize = TextSize,
        TextColor = TextColor,
        Spacing = 6,
        Padding = 12,
        // Opaque: colors blend in linear space, where even a little of something bright behind shows, and makes the text hard to read
        Panel = new UIBoxStyle(new Rgba32F(0.03f, 0.04f, 0.05f, 1)) { BorderColor = new Rgba32F(1, 1, 1, 0.14f), BorderWidth = 1, CornerRadius = 6 },
        Box = new UIBoxStyle(new Rgba32F(1, 1, 1, 0.14f))
    };

    // A page's lines, which are buttons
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

    // The height of a line of text in each size
    private readonly float _lineHeight;
    private readonly float _smallLineHeight;

    // The pages that are open, from the first, which is always there; the last is shown. The console can be on top of any
    private readonly List<OpenPage> _pages = [new(string.Empty, false)];
    private bool _isTextInputStarted;
    private bool _wasTextInputActive;

    // Set when the key that opens and closes the menu is pressed, so that the text it writes doesn't go to the console or the game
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

    /// <summary>
    ///     Gets a value indicating whether the menu is open.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the console is shown, when the menu is open.
    /// </summary>
    public bool IsConsoleOpen => _pages[^1].IsConsole;

    /// <summary>
    ///     Gets the page that's shown, or that the console is over: its name, after those of the pages it's in with a <c>/</c> between them,
    ///     as <see cref="Command.Menu" /> has it, such as <c>Outpost/State</c>, or an empty string for the first page.
    /// </summary>
    public string Page => _pages[^1].Path;

    /// <summary>
    ///     Attempts to create the developer menu for a window.
    /// </summary>
    /// <param name="device">The device to draw with, which has claimed the window.</param>
    /// <param name="window">The window it's drawn in, and whose keys and mouse it uses.</param>
    /// <param name="font">The font of its texts, with the glyphs of ASCII at least.</param>
    /// <param name="menu">If successful, the menu; otherwise, <c>null</c>.</param>
    /// <returns>
    ///     <c>true</c> if the menu was created; otherwise, <c>false</c>, such as in a build without developer commands.
    /// </returns>
    /// <exception cref="ArgumentException">The window hasn't been claimed by a GPU device.</exception>
    public static bool TryCreate(
        GpuDevice device,
        Window window,
        GpuFont font,
        [NotNullWhen(true)] out DeveloperMenu? menu)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(font);
        menu = null;

        // A feature switch: without developer commands, NativeAOT leaves out the rest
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

    /// <summary>
    ///     Opens the menu, at the page that was shown when it closed.
    /// </summary>
    public void Open()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        IsOpen = true;
        FocusPage();
        UpdateTextInput();
    }

    /// <summary>
    ///     Opens the menu at its console.
    /// </summary>
    /// <param name="line">What's typed in it, such as the start of a command, or <c>null</c> for what was typed before.</param>
    public void OpenConsole(string? line = null)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ShowConsole(line);
        IsOpen = true;
        UpdateTextInput();
    }

    /// <summary>
    ///     Closes the menu. It opens again where it was.
    /// </summary>
    public void Close()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        IsOpen = false;
        UpdateTextInput();
    }

    /// <summary>
    ///     Gives an event to the menu. Call it for every event before the game handles it, from <c>Application.OnPreviewEvent</c>.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns>
    ///     <c>true</c> if the menu took the event, so that the game shouldn't handle it; otherwise, <c>false</c>. While it's open, it takes
    ///     key presses, text, gamepad button presses, and the mouse over it, but not key and button releases, so that none stays down in
    ///     the game.
    /// </returns>
    public bool HandleEvent(in SDL_Event e)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_KEY_DOWN when e.key.windowID.Data == _windowId:
                return HandleKeyDown(e);
            case SDL_EventType.SDL_EVENT_KEY_UP when IsOpen && !IsConsoleOpen:
                // A button that Enter pressed is released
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
                // The left stick moves the focus too; the game still gets it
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

    /// <summary>
    ///     Draws the menu, if it's open, over what's drawn in the texture, in a render pass of its own. Call it each frame after the game's
    ///     render pass.
    /// </summary>
    /// <param name="commandBuffer">The command buffer of the frame.</param>
    /// <param name="texture">The window's texture, or <c>null</c> if there's none in this frame, as when the window is minimized.</param>
    /// <param name="deltaTime">The time since the previous frame.</param>
    public void Draw(
        GpuCommandBuffer commandBuffer,
        GpuTexture? texture,
        TimeSpan deltaTime)
    {
        ArgumentNullException.ThrowIfNull(commandBuffer);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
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

        // What doesn't fit, such as a line that's too long, is cut off at the panel's edges
        renderPass.SetScissorRectangle(ToPixels(area, scale, screenSize));
        _ui.Draw(renderPass);
        renderPass.End();
    }

    /// <inheritdoc />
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

    // Points at the display's scale, as large as text elsewhere on it, but small enough for the menu to fit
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
        // The key writes a ` too, which comes after it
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

    // Escape, or a gamepad's east button: to the page before, and from the first page, out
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

    // Text is typed in the console, and only while it's shown, since some systems keep keys for themselves until text input stops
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

        // The game's own text input goes on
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

    // A page that's open, and its line that has the focus, for when it's shown again
    private sealed class OpenPage(string path, bool isConsole)
    {
        public string Path { get; } = path;

        public bool IsConsole { get; } = isConsole;

        public int FocusedIndex { get; set; }

        public int FirstShownIndex { get; set; }
    }
}
