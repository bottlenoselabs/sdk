// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     How a test's gamepad rumbles, which SDL writes here. It has to stay where it is in memory while the gamepad is connected.
/// </summary>
internal unsafe struct TestRumble
{
    public ushort LowFrequency;
    public ushort HighFrequency;
    public ushort LeftTrigger;
    public ushort RightTrigger;

    public static void Connect(TestRumble* rumble, ref SDL_VirtualJoystickDesc description)
    {
        description.userdata = rumble;
        description.Rumble = new FnPtr_VoidPtr_Ushort_Ushort_CBool(&SetRumble);
        description.RumbleTriggers = new FnPtr_VoidPtr_Ushort_Ushort_CBool(&SetTriggersRumble);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static CBool SetRumble(
        void* rumble,
        ushort lowFrequency,
        ushort highFrequency)
    {
        ((TestRumble*)rumble)->LowFrequency = lowFrequency;
        ((TestRumble*)rumble)->HighFrequency = highFrequency;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static CBool SetTriggersRumble(
        void* rumble,
        ushort left,
        ushort right)
    {
        ((TestRumble*)rumble)->LeftTrigger = left;
        ((TestRumble*)rumble)->RightTrigger = right;
        return true;
    }
}
