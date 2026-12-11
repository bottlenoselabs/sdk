// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.IO.Pipes;

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe partial class CrashWatcher
{
    private const int StandardInput = 0;
    private const int StandardError = 2;
    private const int PassedOnStandardError = 3;
    private const int FileActionsSize = 256;

    private static Result<CrashWatcher> StartOnPosix(string[] arguments, string settings)
    {
        var functionsResult = PosixFunctions.Load();
        if (!functionsResult.TryGetValue(out var functions))
        {
            return functionsResult.Error;
        }

        AnonymousPipeServerStream? control = null;
        AnonymousPipeServerStream? standardError = null;
        try
        {
            control = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.None);
            standardError = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.None);
            var controlReader = (int)control.ClientSafePipeHandle.DangerousGetHandle();
            var standardErrorReader = (int)standardError.ClientSafePipeHandle.DangerousGetHandle();
            if (controlReader < PassedOnStandardError || standardErrorReader <= PassedOnStandardError)
            {
                return new Error(ErrorCode.NotSupported, "The standard input, output or error isn't open.");
            }

            var spawned = Spawn(functions, arguments, GetEnvironment(settings), controlReader, standardErrorReader);
            control.DisposeLocalCopyOfClientHandle();
            standardError.DisposeLocalCopyOfClientHandle();
            if (spawned.IsError)
            {
                return spawned.Error;
            }

            _ = functions.Dup2((int)standardError.SafePipeHandle.DangerousGetHandle(), StandardError);
            var watcher = new CrashWatcher(control);
            control = null;
            return watcher;
        }
        catch (IOException e)
        {
            return new Error(ErrorCode.NativeFunctionFailed, e.Message);
        }
        finally
        {
            control?.Dispose();
            standardError?.Dispose();
        }
    }

    private static Result Spawn(
        in PosixFunctions functions,
        string[] arguments,
        string[] environment,
        int controlReader,
        int standardErrorReader)
    {
        var strings = new List<nint>();
        var fileActions = stackalloc long[FileActionsSize / sizeof(long)];
        try
        {
            var argumentPointers = AllocateStrings(arguments, strings);
            var environmentPointers = AllocateStrings(environment, strings);
            var error = functions.FileActionsInit(fileActions);
            if (error != 0)
            {
                return PosixFunctionFailed("posix_spawn_file_actions_init", error);
            }

            try
            {
                error = functions.FileActionsAddDup2(fileActions, controlReader, StandardInput);
                if (error == 0)
                {
                    error = functions.FileActionsAddDup2(fileActions, standardErrorReader, PassedOnStandardError);
                }

                if (error != 0)
                {
                    return PosixFunctionFailed("posix_spawn_file_actions_adddup2", error);
                }

                int processId;
                error = functions.Spawn(&processId, argumentPointers[0], fileActions, null, argumentPointers, environmentPointers);
                return error == 0 ? Result.Success : PosixFunctionFailed("posix_spawn", error);
            }
            finally
            {
                _ = functions.FileActionsDestroy(fileActions);
            }
        }
        finally
        {
            FreeStrings(strings);
        }
    }

    private static Error PosixFunctionFailed(string functionName, int error)
    {
        return new Error(ErrorCode.NativeFunctionFailed, $"{functionName} failed: {Marshal.GetPInvokeErrorMessage(error)}");
    }

    private readonly struct PosixFunctions
    {
        public readonly delegate* unmanaged<int*, byte*, void*, void*, byte**, byte**, int> Spawn;
        public readonly delegate* unmanaged<void*, int> FileActionsInit;
        public readonly delegate* unmanaged<void*, int, int, int> FileActionsAddDup2;
        public readonly delegate* unmanaged<void*, int> FileActionsDestroy;
        public readonly delegate* unmanaged<int, int, int> Dup2;

        private PosixFunctions(nint library)
        {
            Spawn = (delegate* unmanaged<int*, byte*, void*, void*, byte**, byte**, int>)NativeLibrary.GetExport(library, "posix_spawn");
            FileActionsInit = (delegate* unmanaged<void*, int>)NativeLibrary.GetExport(library, "posix_spawn_file_actions_init");
            FileActionsAddDup2 = (delegate* unmanaged<void*, int, int, int>)NativeLibrary.GetExport(library, "posix_spawn_file_actions_adddup2");
            FileActionsDestroy = (delegate* unmanaged<void*, int>)NativeLibrary.GetExport(library, "posix_spawn_file_actions_destroy");
            Dup2 = (delegate* unmanaged<int, int, int>)NativeLibrary.GetExport(library, "dup2");
        }

        public static Result<PosixFunctions> Load()
        {
            var libraryName = OperatingSystem.IsMacOS() ? "/usr/lib/libSystem.B.dylib" : "libc.so.6";
            if (!NativeLibrary.TryLoad(libraryName, out var library))
            {
                return new Error(ErrorCode.NativeLibraryMissing, $"'{libraryName}' couldn't be loaded.");
            }

            try
            {
                return new PosixFunctions(library);
            }
            catch (EntryPointNotFoundException e)
            {
                return new Error(ErrorCode.NativeFunctionFailed, e.Message);
            }
        }
    }
}
