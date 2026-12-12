// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe partial class CrashWatcher
{
    private const int CapturedFrameCount = 128;
    private const int MaximumFrameCount = 64;
    private const int CrashTextSize = 8192;
    private const int ModulePathLength = 520;
    private const uint WindowsStackOverflow = 0xC00000FD;
    private const int WindowsContinueSearch = 0;
    private const int X64ContextSize = 1232;
    private const int X64ContextAlignment = 16;
    private const int X64ContextFlags = 0x30;
    private const uint X64ContextFull = 0x10000B;
    private const int X64ContextStackPointer = 0x98;
    private const int X64ContextInstructionPointer = 0xF8;

    private static CrashWatcher? _windowsCrashWatcher;
    private static delegate* unmanaged<WindowsExceptionPointers*, int> _previousWindowsFilter;

    private static Result<CrashWatcher> StartOnWindows(string[] arguments, string settings)
    {
        var strings = new List<nint>();
        var properties = SDL_CreateProperties();
        var environment = SDL_CreateEnvironment(true);
        try
        {
            if (properties == 0)
            {
                return Error.NativeFunctionFailed(nameof(SDL_CreateProperties));
            }

            if (environment == null)
            {
                return Error.NativeFunctionFailed(nameof(SDL_CreateEnvironment));
            }

            var name = AllocateString(CrashWatcherSettings.Variable, strings);
            var value = AllocateString(settings, strings);
            if (!SDL_SetEnvironmentVariable(environment, new CString(name), new CString(value), true))
            {
                return Error.NativeFunctionFailed(nameof(SDL_SetEnvironmentVariable));
            }

            _ = SDL_SetPointerProperty(properties, SDL_PROP_PROCESS_CREATE_ARGS_POINTER, AllocateStrings(arguments, strings));
            _ = SDL_SetPointerProperty(properties, SDL_PROP_PROCESS_CREATE_ENVIRONMENT_POINTER, environment);
            _ = SDL_SetNumberProperty(properties, SDL_PROP_PROCESS_CREATE_STDIN_NUMBER, (long)SDL_ProcessIO.SDL_PROCESS_STDIO_APP);
            _ = SDL_SetBooleanProperty(properties, SDL_PROP_PROCESS_CREATE_BACKGROUND_BOOLEAN, true);
            var process = SDL_CreateProcessWithProperties(properties);
            if (process == null)
            {
                return Error.NativeFunctionFailed(nameof(SDL_CreateProcessWithProperties));
            }

            var watcher = new CrashWatcher(process);
            watcher.TellWindowsCrashes();
            return watcher;
        }
        finally
        {
            if (properties != 0)
            {
                SDL_DestroyProperties(properties);
            }

            if (environment != null)
            {
                SDL_DestroyEnvironment(environment);
            }

            FreeStrings(strings);
        }
    }

    private void TellWindowsCrashes()
    {
        var contextStorage = stackalloc byte[X64ContextSize + X64ContextAlignment];
        var context = AlignX64Context(contextStorage);
        new Span<byte>(context, X64ContextSize).Clear();
        var callers = stackalloc nuint[2];
        callers[0] = FindUnwindFunction();
        callers[1] = 0;
        *(nuint*)(context + X64ContextStackPointer) = (nuint)callers;
        var pointers = new WindowsExceptionPointers { Context = context };

        Span<byte> text = stackalloc byte[CrashTextSize];
        _ = WriteWindowsCrash(&pointers, text);
        Send([]);
        var filter = (delegate* unmanaged<WindowsExceptionPointers*, int>)&OnUnhandledWindowsException;
        _ = filter(null);
        _windowsCrashWatcher = this;
        _previousWindowsFilter = (delegate* unmanaged<WindowsExceptionPointers*, int>)SetUnhandledExceptionFilter((nint)filter);
    }

    private static nuint FindUnwindFunction()
    {
        nint function = 0;
        _ = NativeLibrary.TryLoad("ntdll.dll", out var library) &&
            NativeLibrary.TryGetExport(library, "RtlVirtualUnwind", out function);
        return (nuint)function;
    }

    [UnmanagedCallersOnly]
    private static int OnUnhandledWindowsException(WindowsExceptionPointers* pointers)
    {
        var watcher = _windowsCrashWatcher;
        var isTelling = watcher != null &&
                        pointers != null &&
                        pointers->Record != null &&
                        pointers->Context != null &&
                        pointers->Record->Code != WindowsStackOverflow &&
                        Interlocked.Exchange(ref watcher._hasTold, 1) == 0;
        if (isTelling)
        {
            Span<byte> text = stackalloc byte[CrashTextSize];
            var length = WriteWindowsCrash(pointers, text);
            watcher!.Send(text[..length]);
        }

        var previousFilter = _previousWindowsFilter;
        return previousFilter == null ? WindowsContinueSearch : previousFilter(pointers);
    }

    private static int WriteWindowsCrash(WindowsExceptionPointers* pointers, Span<byte> destination)
    {
        var record = pointers->Record;
        var frames = stackalloc nint[MaximumFrameCount];
        var stack = new Span<nint>(frames, MaximumFrameCount);
        var frameCount = RuntimeInformation.ProcessArchitecture == Architecture.X64
            ? UnwindX64Stack(pointers->Context, stack)
            : CaptureStack(record, stack);
        var code = record == null ? 0 : record->Code;
        var address = record == null ? frames[0] : record->Address;
        var hasAccess = record != null && WindowsCrash.HasAccess(code, record->ParameterCount);
        var writer = new WindowsCrash.Writer(destination);
        writer.WriteHeader(code, (ulong)address, hasAccess, hasAccess ? record->Parameter0 : 0, hasAccess ? record->Parameter1 : 0);

        var modulePath = stackalloc char[ModulePathLength];
        for (var i = 0; i < frameCount; i++)
        {
            WriteWindowsFrame(ref writer, frames[i], modulePath);
        }

        return writer.Length;
    }

    private static int UnwindX64Stack(void* crashContext, Span<nint> frames)
    {
        var contextStorage = stackalloc byte[X64ContextSize + X64ContextAlignment];
        var context = AlignX64Context(contextStorage);
        Buffer.MemoryCopy(crashContext, context, X64ContextSize, X64ContextSize);
        *(uint*)(context + X64ContextFlags) = X64ContextFull;
        var instructionPointer = (nuint*)(context + X64ContextInstructionPointer);
        var stackPointer = (nuint*)(context + X64ContextStackPointer);

        nuint stackStart;
        nuint stackEnd;
        GetCurrentThreadStackLimits(&stackStart, &stackEnd);

        var count = 0;
        var hasCaller = true;
        while (hasCaller && count < frames.Length)
        {
            var address = *instructionPointer;
            frames[count] = (nint)address;

            nuint moduleBase = 0;
            var function = address == 0 ? null : RtlLookupFunctionEntry(address, &moduleBase, null);
            var isOnStack = *stackPointer >= stackStart && *stackPointer <= stackEnd - (nuint)sizeof(nuint);
            var isLeaf = function == null && count == 0;
            if (!isOnStack || (function == null && !isLeaf))
            {
                hasCaller = false;
            }
            else if (isLeaf)
            {
                *instructionPointer = *(nuint*)*stackPointer;
                *stackPointer += (nuint)sizeof(nuint);
            }
            else
            {
                void* handlerData;
                nuint establisherFrame;
                _ = RtlVirtualUnwind(
                    0,
                    moduleBase,
                    address,
                    function,
                    context,
                    &handlerData,
                    &establisherFrame,
                    null);
            }

            count++;
            hasCaller = hasCaller && *instructionPointer != 0;
        }

        return count;
    }

    private static int CaptureStack(WindowsExceptionRecord* record, Span<nint> frames)
    {
        var captured = stackalloc nint[CapturedFrameCount];
        var capturedCount = (int)RtlCaptureStackBackTrace(0, CapturedFrameCount, captured, null);
        var address = record == null ? captured[0] : record->Address;
        var firstFrame = new ReadOnlySpan<nint>(captured, capturedCount).IndexOf(address);
        if (firstFrame < 0)
        {
            frames[0] = address;
            return 1;
        }

        var count = Math.Min(capturedCount - firstFrame, frames.Length);
        new ReadOnlySpan<nint>(captured + firstFrame, count).CopyTo(frames);
        return count;
    }

    private static byte* AlignX64Context(byte* storage)
    {
        var alignment = (nuint)X64ContextAlignment;
        return (byte*)(((nuint)storage + alignment - 1) & ~(alignment - 1));
    }

    private static void WriteWindowsFrame(
        ref WindowsCrash.Writer writer,
        nint address,
        char* modulePath)
    {
        nint moduleBase;
        _ = RtlPcToFileHeader(address, &moduleBase);
        var length = moduleBase == 0 ? 0 : (int)GetModuleFileNameW(moduleBase, modulePath, ModulePathLength);
        var moduleName = Path.GetFileName(new ReadOnlySpan<char>(modulePath, length));
        writer.WriteFrame((ulong)address, (ulong)moduleBase, moduleName);
    }

    [LibraryImport("kernel32.dll", EntryPoint = "SetUnhandledExceptionFilter")]
    private static partial nint SetUnhandledExceptionFilter(nint filter);

    [LibraryImport("kernel32.dll", EntryPoint = "RtlCaptureStackBackTrace")]
    private static partial ushort RtlCaptureStackBackTrace(
        uint framesToSkip,
        uint framesToCapture,
        nint* backTrace,
        uint* backTraceHash);

    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentThreadStackLimits")]
    private static partial void GetCurrentThreadStackLimits(nuint* start, nuint* end);

    [LibraryImport("kernel32.dll", EntryPoint = "RtlLookupFunctionEntry")]
    private static partial void* RtlLookupFunctionEntry(
        nuint address,
        nuint* moduleBase,
        void* historyTable);

    [LibraryImport("kernel32.dll", EntryPoint = "RtlVirtualUnwind")]
    private static partial void* RtlVirtualUnwind(
        uint handlerType,
        nuint moduleBase,
        nuint address,
        void* function,
        void* context,
        void** handlerData,
        nuint* establisherFrame,
        void* contextPointers);

    [LibraryImport("kernel32.dll", EntryPoint = "RtlPcToFileHeader")]
    private static partial nint RtlPcToFileHeader(nint address, nint* moduleBase);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleFileNameW")]
    private static partial uint GetModuleFileNameW(
        nint module,
        char* fileName,
        uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowsExceptionPointers
    {
        public WindowsExceptionRecord* Record;
        public byte* Context;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowsExceptionRecord
    {
        public uint Code;
        public uint Flags;
        public WindowsExceptionRecord* Inner;
        public nint Address;
        public uint ParameterCount;
        public nuint Parameter0;
        public nuint Parameter1;
    }
}
