// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public abstract class Poolable<TSelf> : IPoolable<TSelf>, IDisposable
    where TSelf : class, IPoolable<TSelf>
{
    private bool _isDisposed;

    Pool<TSelf> IPoolable<TSelf>.Pool => Pool;

    protected bool IsDisposed { get; }

    protected Pool<TSelf> Pool { get; private set; } = null!;

    protected PoolReturnDelegate<TSelf>? ReturnToPool { get; private set; }

    protected Poolable()
    {
        if (Checks.IsEnabled && this is not TSelf)
        {
            Checks.Fail($"{GetType().Name} derives from Poolable<{typeof(TSelf).Name}>, and its type argument has to be {GetType().Name} itself.");
        }
    }

#pragma warning disable CA1033
    void IPoolable<TSelf>.Initialize(
        Pool<TSelf> pool,
        PoolReturnDelegate<TSelf> poolReturn)
    {
        Pool = pool;
        ReturnToPool = poolReturn;
    }
#pragma warning restore CA1033

    void IPoolable<TSelf>.Reset()
    {
        Reset();
    }

#pragma warning disable CA1063
    public void Dispose()
#pragma warning restore CA1063
    {
        if (_isDisposed)
        {
            return;
        }

        if (TryToReturnPrivate())
        {
            return;
        }

        var isDisposed = Interlocked.CompareExchange(ref _isDisposed, true, false);
        if (isDisposed)
        {
            return;
        }

        Dispose(true);
        GC.SuppressFinalize(this);
    }

    internal bool TryToReturnToPool()
    {
        return TryToReturnPrivate();
    }

    protected virtual void Dispose(bool isDisposing)
    {
        Pool = null!;
        ReturnToPool = null;
    }

    protected abstract void Reset();

    private bool TryToReturnPrivate()
    {
        var poolableInstance = this as TSelf;
        return ReturnToPool?.Invoke(poolableInstance!) ?? false;
    }
}
