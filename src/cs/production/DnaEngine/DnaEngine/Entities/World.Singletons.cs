// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
    public void SetSingleton<T>(in T singleton)
        where T : unmanaged
    {
        if (!CheckUsable("World.SetSingleton") || !CheckSingletonType<T>("World.SetSingleton"))
        {
            return;
        }

        var store = GetSingletonStore<T>();
        WaitToWrite(store.Use);
        store.Value = singleton;
        store.IsSet = true;
    }

    public ref T GetSingleton<T>()
        where T : unmanaged
    {
        if (!CheckUsable("World.GetSingleton") || !CheckSingletonType<T>("World.GetSingleton"))
        {
            return ref Missing<T>.Value;
        }

        var store = GetSingletonStore<T>();
        if (!store.IsSet)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail(_logger, $"World.GetSingleton<{typeof(T).Name}> needs the singleton to be set, and it isn't. Set it with World.SetSingleton first.");
            }

            return ref Missing<T>.Value;
        }

        WaitToWrite(store.Use);
        return ref store.Value;
    }

    public bool HasSingleton<T>()
        where T : unmanaged
    {
        return CheckUsable("World.HasSingleton") && CheckSingletonType<T>("World.HasSingleton") && GetSingletonStore<T>().IsSet;
    }

    private bool CheckSingletonType<T>(string function)
        where T : unmanaged
    {
        var type = ComponentType.Of<T>();
        if (type.Storage == ComponentStorage.Singleton)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"{function}<{type.Name}> is for singletons, and {type.Name} isn't one. Add [Singleton] to {type.Name}, or use World.Set for a component.");
        }

        return false;
    }
}
