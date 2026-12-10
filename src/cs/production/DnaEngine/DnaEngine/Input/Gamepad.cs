// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Gamepad : NativeHandleTyped<SDL_Gamepad>
{
    public int Id { get; }

    public string Name { get; }

    public string Mapping { get; }

    public Vector2 LeftStick => new(GetAxis(GamepadAxis.LeftX), GetAxis(GamepadAxis.LeftY));

    public Vector2 RightStick => new(GetAxis(GamepadAxis.RightX), GetAxis(GamepadAxis.RightY));

    public float LeftTrigger => GetAxis(GamepadAxis.LeftTrigger);

    public float RightTrigger => GetAxis(GamepadAxis.RightTrigger);

    public bool CanRumble => HasCapability(SDL_PROP_GAMEPAD_CAP_RUMBLE_BOOLEAN);

    public bool CanRumbleTriggers => HasCapability(SDL_PROP_GAMEPAD_CAP_TRIGGER_RUMBLE_BOOLEAN);

    internal Gamepad(SDL_Gamepad* handle)
        : base(handle)
    {
        Id = (int)SDL_GetGamepadID(handle).Data;
        Name = CString.ToString(SDL_GetGamepadName(handle));

        var mapping = SDL_GetGamepadMapping(handle);
        Mapping = CString.ToString(mapping);
        SDL_free((void*)(IntPtr)mapping);
    }

    public static string GetMappingName(GamepadButton button)
    {
        return CString.ToString(SDL_GetGamepadStringForButton((SDL_GamepadButton)button));
    }

    public static string GetMappingName(GamepadAxis axis)
    {
        return CString.ToString(SDL_GetGamepadStringForAxis((SDL_GamepadAxis)axis));
    }

    public float GetAxis(GamepadAxis axis)
    {
        return IsDisposed ? 0 : Joystick.NormalizeAxis(SDL_GetGamepadAxis(HandleTyped, (SDL_GamepadAxis)axis));
    }

    public bool IsButtonDown(GamepadButton button)
    {
        return !IsDisposed && SDL_GetGamepadButton(HandleTyped, (SDL_GamepadButton)button);
    }

    public Result Rumble(
        float lowFrequency,
        float highFrequency,
        TimeSpan duration)
    {
        var milliseconds = ToRumbleMilliseconds(nameof(Rumble), duration);
        if (!CanRumble)
        {
            return new Error(ErrorCode.NotSupported, "The gamepad can't rumble.");
        }

        if (!SDL_RumbleGamepad(HandleTyped, ToRumbleStrength(lowFrequency), ToRumbleStrength(highFrequency), milliseconds))
        {
            return Error.NativeFunctionFailed(nameof(SDL_RumbleGamepad));
        }

        return Result.Success;
    }

    public Result RumbleTriggers(
        float left,
        float right,
        TimeSpan duration)
    {
        var milliseconds = ToRumbleMilliseconds(nameof(RumbleTriggers), duration);
        if (!CanRumbleTriggers)
        {
            return new Error(ErrorCode.NotSupported, "The gamepad's triggers can't rumble.");
        }

        if (!SDL_RumbleGamepadTriggers(HandleTyped, ToRumbleStrength(left), ToRumbleStrength(right), milliseconds))
        {
            return Error.NativeFunctionFailed(nameof(SDL_RumbleGamepadTriggers));
        }

        return Result.Success;
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            SDL_CloseGamepad(HandleTyped);
        }

        base.Dispose(isDisposing);
    }

    private static ushort ToRumbleStrength(float strength)
    {
        return (ushort)MathF.Round(Math.Clamp(strength, 0, 1) * ushort.MaxValue);
    }

    private static uint ToRumbleMilliseconds(string function, TimeSpan duration)
    {
        if (Checks.IsEnabled && duration < TimeSpan.Zero)
        {
            Checks.Fail($"Gamepad.{function} rumbles for a duration of at least 0, not {duration}.");
        }

        return (uint)Math.Clamp(Math.Ceiling(duration.TotalMilliseconds), 1, ushort.MaxValue);
    }

    private bool HasCapability(CString name)
    {
        return !IsDisposed && SDL_GetBooleanProperty(SDL_GetGamepadProperties(HandleTyped), name, default_value: false);
    }
}
