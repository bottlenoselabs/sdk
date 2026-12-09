// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal enum TestCommand : byte
{
    Step,

    Replay,

    GetWindows,

    Screenshot,

    ResizeWindow,

    CloseWindow,

    Key,

    Text,

    MouseMove,

    MouseButton,

    MouseWheel,

    MouseConnection,

    KeyboardConnection,

    DropFile,

    Touch,

    ConnectGamepad,

    ConnectJoystick,

    DisconnectJoystick,

    GetRumble,

    JoystickButton,

    JoystickAxis,

    JoystickHat,

    PenMove,

    PenAxis,

    GetClipboard,

    SetClipboard,

    ConnectCamera,

    CameraPermission,

    CameraFrame,

    Command
}
