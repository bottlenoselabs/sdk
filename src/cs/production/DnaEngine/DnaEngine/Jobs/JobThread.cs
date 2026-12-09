// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe partial class JobThread
{
    private const uint QosClassUserInteractive = 0x21;
    private const uint QosClassUtility = 0x11;

    private const int PthreadCreateDetached = 2;

    private const int PthreadAttributesSize = 64;

    private const int StackSize = 2 * 1024 * 1024;

    private const int LinuxLowestPriority = 19;

    private readonly string _name;
    private readonly bool _isBackground;
    private readonly Action _run;

    private JobThread(
        string name,
        bool isBackground,
        Action run)
    {
        _name = name;
        _isBackground = isBackground;
        _run = run;
    }

    public static void Start(
        string name,
        bool isBackground,
        Action run)
    {
        var thread = new JobThread(name, isBackground, run);
        if (OperatingSystem.IsMacOS() && thread.TryStartOnMacOS())
        {
            return;
        }

        var managedThread = new Thread(thread.Run, StackSize)
        {
            Name = name,
            IsBackground = true
        };

        if (isBackground && OperatingSystem.IsWindows())
        {
            managedThread.Priority = ThreadPriority.Lowest;
        }

        managedThread.Start();
    }

    private void Run()
    {
        if (_isBackground && OperatingSystem.IsLinux())
        {
            LowerPriorityOnLinux();
        }

        _run();
    }

    private bool TryStartOnMacOS()
    {
        var attributes = stackalloc byte[PthreadAttributesSize];
        if (PthreadAttrInit(attributes) != 0)
        {
            return false;
        }

        try
        {
            _ = PthreadAttrSetQosClass(attributes, _isBackground ? QosClassUtility : QosClassUserInteractive, 0);
            _ = PthreadAttrSetStackSize(attributes, StackSize);
            _ = PthreadAttrSetDetachState(attributes, PthreadCreateDetached);
            var handle = GCHandle.Alloc(this);
            nint thread;
            if (PthreadCreate(&thread, attributes, &RunOnMacOS, GCHandle.ToIntPtr(handle)) == 0)
            {
                return true;
            }

            handle.Free();
            return false;
        }
        finally
        {
            _ = PthreadAttrDestroy(attributes);
        }
    }

    [UnmanagedCallersOnly]
    private static nint RunOnMacOS(nint argument)
    {
        var handle = GCHandle.FromIntPtr(argument);
        var thread = (JobThread)handle.Target!;
        handle.Free();
        Thread.CurrentThread.Name = thread._name;
        thread._run();
        return 0;
    }

    private static void LowerPriorityOnLinux()
    {
        try
        {
            _ = LinuxSetPriority(0, (uint)LinuxGetThreadId(), LinuxLowestPriority);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
        }
    }

    [LibraryImport("libSystem.dylib", EntryPoint = "pthread_attr_init")]
    private static partial int PthreadAttrInit(byte* attributes);

    [LibraryImport("libSystem.dylib", EntryPoint = "pthread_attr_destroy")]
    private static partial int PthreadAttrDestroy(byte* attributes);

    [LibraryImport("libSystem.dylib", EntryPoint = "pthread_attr_set_qos_class_np")]
    private static partial int PthreadAttrSetQosClass(
        byte* attributes,
        uint qosClass,
        int relativePriority);

    [LibraryImport("libSystem.dylib", EntryPoint = "pthread_attr_setstacksize")]
    private static partial int PthreadAttrSetStackSize(byte* attributes, nuint stackSize);

    [LibraryImport("libSystem.dylib", EntryPoint = "pthread_attr_setdetachstate")]
    private static partial int PthreadAttrSetDetachState(byte* attributes, int detachState);

    [LibraryImport("libSystem.dylib", EntryPoint = "pthread_create")]
    private static partial int PthreadCreate(
        nint* thread,
        byte* attributes,
        delegate* unmanaged<nint, nint> start,
        nint argument);

    [LibraryImport("libc", EntryPoint = "setpriority")]
    private static partial int LinuxSetPriority(
        int which,
        uint who,
        int priority);

    [LibraryImport("libc", EntryPoint = "gettid")]
    private static partial int LinuxGetThreadId();
}
