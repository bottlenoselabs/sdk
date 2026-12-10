// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.ComponentModel;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class BaseOptions : Disposable
{
    private INativeAllocator? _ownedAllocator;

    protected internal INativeAllocator Allocator { get; private set; }

    protected BaseOptions(INativeAllocator? allocator = null)
    {
        if (allocator == null)
        {
            Allocator = new ArenaNativeAllocator(1024);
            _ownedAllocator = Allocator;
        }
        else
        {
            Allocator = allocator;
            _ownedAllocator = null;
        }

        Reset();
    }

    public void Reset()
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail($"{GetType().Name}.Reset is for options that aren't disposed, and these were disposed.");
            return;
        }

        OnReset();
        Allocator.Reset();
    }

    protected abstract void OnReset();

    protected override void Dispose(bool isDisposing)
    {
        Allocator.Reset();
        var allocatorDisposable = _ownedAllocator as IDisposable;
        allocatorDisposable?.Dispose();
        _ownedAllocator = null;
    }
}
