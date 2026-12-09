// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine;
using Microsoft.Extensions.Logging;

namespace Examples;

internal abstract partial class ExampleGame<TGame>(
    ApplicationOptions options,
    ImmutableArray<ExampleInfo<TGame>> examples,
    int firstExample,
    ImmutableArray<string> arguments) : Application(options)
    where TGame : ExampleGame<TGame>
{
    private int _index = firstExample;
    private bool _hasChanged;
    private Example? _example;
    private Size _exampleWindowSize = new() { Width = Example.Width, Height = Example.Height };

    public Window Window { get; protected set; } = null!;

    public ImmutableArray<string> Arguments => _hasChanged ? [] : arguments;

    public int ExitCode { get; private set; }

    public void FailExample()
    {
        var example = examples[_index];
        var failedExample = _hasChanged ? CreateFailedExample(example.Name) : null;
        if (failedExample == null)
        {
            ExitWithError(GetFailedMessage(example.Title));
            return;
        }

        LogError(Logger, GetFailedMessage(example.Title));
        _example!.OnStop();
        _example = failedExample;
        ShowStatus();
    }

    protected virtual string GetFailedMessage(string title)
    {
        return $"{title} doesn't work here.";
    }

    protected virtual Example? CreateFailedExample(string name)
    {
        return null;
    }

    protected virtual void OnExampleStarting()
    {
    }

    protected void StartExample()
    {
        StopExample();
        OnExampleStarting();
        _example = examples[_index].Create((TGame)this);
        SetWindowSize(_example.StartWindowSize);
        if (_example.TryStart())
        {
            ShowStatus();
        }
        else
        {
            FailExample();
        }
    }

    protected void StopExample()
    {
        _example?.OnStop();
        _example = null;
    }

    protected void ExitWithError(string message)
    {
        LogError(Logger, message);
        ExitCode = 1;
        Exit();
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        var usesNumberKeys = _example?.UsesNumberKeys ?? false;
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
        }
        else if (e.Key == KeyboardKey.PageUp || (e.Key == KeyboardKey.Number1 && !usesNumberKeys))
        {
            ChangeExample(-1);
        }
        else if (e.Key == KeyboardKey.PageDown || (e.Key == KeyboardKey.Number2 && !usesNumberKeys))
        {
            ChangeExample(1);
        }
        else
        {
            _example?.OnKeyDown(e);
            ShowStatus();
        }
    }

    protected override void OnKeyUp(in KeyboardEvent e)
    {
        _example?.OnKeyUp(e);
    }

    protected override void OnKeyboardDisconnected(int keyboardId)
    {
        _example?.OnKeyboardDisconnected(keyboardId);
    }

    protected override void OnFileDropped(in FileDropEvent e)
    {
        _example?.OnFileDropped(e);
    }

    protected override void OnMouseMove(in MouseMoveEvent e)
    {
        _example?.OnMouseMove(e);
    }

    protected override void OnMouseDown(in MouseButtonEvent e)
    {
        _example?.OnMouseDown(e);
    }

    protected override void OnMouseUp(in MouseButtonEvent e)
    {
        _example?.OnMouseUp(e);
    }

    protected override void OnMouseDisconnected(int mouseId)
    {
        _example?.OnMouseDisconnected(mouseId);
    }

    protected override void OnJoystickConnected(Joystick joystick)
    {
        _example?.OnJoystickConnected(joystick);
    }

    protected override void OnJoystickDisconnected(Joystick joystick)
    {
        _example?.OnJoystickDisconnected(joystick);
    }

    protected override void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
        _example?.OnJoystickButtonDown(e);
    }

    protected override void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
        _example?.OnJoystickButtonUp(e);
    }

    protected override void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
        _example?.OnJoystickAxisMove(e);
    }

    protected override void OnJoystickHatMove(in JoystickHatEvent e)
    {
        _example?.OnJoystickHatMove(e);
    }

    protected override void OnJoystickBallMove(in JoystickBallEvent e)
    {
        _example?.OnJoystickBallMove(e);
    }

    protected override void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
        _example?.OnJoystickBatteryChanged(e);
    }

    protected override void OnGamepadConnected(Gamepad gamepad)
    {
        _example?.OnGamepadConnected(gamepad);
    }

    protected override void OnGamepadDisconnected(Gamepad gamepad)
    {
        _example?.OnGamepadDisconnected(gamepad);
    }

    protected override void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
        _example?.OnGamepadButtonDown(e);
    }

    protected override void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
        _example?.OnGamepadButtonUp(e);
    }

    protected override void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
        _example?.OnGamepadAxisMove(e);
    }

    protected override void OnPenMove(in PenMoveEvent e)
    {
        _example?.OnPenMove(e);
    }

    protected override void OnPenAxisChanged(in PenAxisEvent e)
    {
        _example?.OnPenAxisChanged(e);
    }

    protected override void OnCameraApproved(Camera camera)
    {
        _example?.OnCameraApproved(camera);
    }

    protected override void OnCameraDenied(Camera camera)
    {
        _example?.OnCameraDenied(camera);
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        if (_example != null)
        {
            _example.Time += deltaTime;
            _example.OnUpdate(deltaTime);
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        _example?.OnDraw();
    }

    protected override void OnExit()
    {
        StopExample();
        Window.Dispose();
    }

    private void ChangeExample(int step)
    {
        _index = (_index + step + examples.Length) % examples.Length;
        _hasChanged = true;
        StartExample();
    }

    private void ShowStatus()
    {
        var title = examples[_index].Title;
        var status = _example?.Status ?? string.Empty;
        Window.Title = status.Length == 0 ? title : $"{title}: {status}";
    }

    private void SetWindowSize(Size size)
    {
        if (size != _exampleWindowSize)
        {
            _exampleWindowSize = size;
            _ = Window.TrySetSize(size.Width, size.Height);
            _ = Window.TryCenter();
        }
    }

    [LoggerMessage(LogLevel.Error, "{Message}")]
    private static partial void LogError(ILogger logger, string message);
}
