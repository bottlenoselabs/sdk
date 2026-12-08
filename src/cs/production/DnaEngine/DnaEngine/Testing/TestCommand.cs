// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The commands a test can send. Input waits in SDL's queue until the next <see cref="Step" />. A window is its ID in SDL, or 0 for the
///     game's first one. See <see cref="TestProtocol" />.
/// </summary>
internal enum TestCommand : byte
{
    /// <summary>
    ///     Frames (int), ticks for each (long), which a replay of input has its own of. Answer: whether the game is exiting (bool), and whether it
    ///     still replays input (bool).
    /// </summary>
    Step,

    /// <summary>
    ///     Frames at most (int), ticks for a frame that the recording doesn't have the time of (long): until the replay of input ends. Answer:
    ///     whether the game is exiting (bool), whether it still replays input (bool), and the frames it played (int).
    /// </summary>
    Replay,

    /// <summary>Answer: a count (int), and for each window its ID (int), title (string), and size in its own units and in pixels (4 ints).</summary>
    GetWindows,

    /// <summary>Window (int). Answer: width and height (2 ints), and the pixels as RGBA, 4 bytes each.</summary>
    Screenshot,

    /// <summary>Window (int), width and height (2 ints).</summary>
    ResizeWindow,

    /// <summary>Window (int).</summary>
    CloseWindow,

    /// <summary>Window (int), keyboard (int), key (uint), whether it's down (bool), whether it repeats (bool).</summary>
    Key,

    /// <summary>Window (int), text (string).</summary>
    Text,

    /// <summary>Window (int), mouse (int), position (2 floats).</summary>
    MouseMove,

    /// <summary>Window (int), mouse (int), button (byte), whether it's down (bool), which click in a row it is (byte).</summary>
    MouseButton,

    /// <summary>Window (int), mouse (int), amount (2 floats).</summary>
    MouseWheel,

    /// <summary>Mouse (int), whether it's connected (bool).</summary>
    MouseConnection,

    /// <summary>Keyboard (int), whether it's connected (bool).</summary>
    KeyboardConnection,

    /// <summary>Window (int), position (2 floats), path (string).</summary>
    DropFile,

    /// <summary>Window (int), finger (int), <see cref="TestTouchPhase" /> (byte), position (2 floats).</summary>
    Touch,

    /// <summary>Answer: the gamepad's ID (uint).</summary>
    ConnectGamepad,

    /// <summary>Counts of axes, buttons and hats (3 ints). Answer: the joystick's ID (uint).</summary>
    ConnectJoystick,

    /// <summary>Joystick or gamepad (int).</summary>
    DisconnectJoystick,

    /// <summary>Gamepad (int). Answer: low frequency, high frequency, left trigger and right trigger (4 floats).</summary>
    GetRumble,

    /// <summary>Joystick or gamepad (int), button (int), whether it's down (bool).</summary>
    JoystickButton,

    /// <summary>Joystick or gamepad (int), axis (int), value (short).</summary>
    JoystickAxis,

    /// <summary>Joystick (int), hat (int), <see cref="DnaEngine.JoystickHat" /> (byte).</summary>
    JoystickHat,

    /// <summary>Window (int), position (2 floats).</summary>
    PenMove,

    /// <summary>Window (int), <see cref="DnaEngine.PenAxis" /> (byte), value (float).</summary>
    PenAxis,

    /// <summary>Answer: the text of the test's clipboard (string).</summary>
    GetClipboard,

    /// <summary>Text (string).</summary>
    SetClipboard,

    /// <summary>Answer: the camera's ID (int).</summary>
    ConnectCamera,

    /// <summary>Camera (int), whether the person says yes (bool).</summary>
    CameraPermission,

    /// <summary>Camera (int), width and height (2 ints), and the pixels as RGBA, 4 bytes each.</summary>
    CameraFrame,

    /// <summary>
    ///     One of the game's commands: its name (string), and its arguments, a count (int) and each (string). Answer: its output (string).
    /// </summary>
    Command
}
