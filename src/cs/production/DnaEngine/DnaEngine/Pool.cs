// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using ObjectDisposedException = System.ObjectDisposedException;

namespace bottlenoselabs.DnaEngine;

public delegate bool PoolReturnDelegate<in T>(T obj);

[PublicAPI]
public partial class Pool<T> : Disposable
    where T : class, IPoolable<T>
{
    protected static readonly string TypeName = typeof(T).Name;

    protected readonly string? Name;

    protected readonly ILogger Logger;

    private readonly PoolReturnDelegate<T> _poolReturnFunc;
    private readonly Func<T> _createFunc;
    private readonly BlockingCollection<T> _availableInstances;
    private readonly ConditionalWeakTable<T, Tracker> _trackers;
    private readonly bool _isEnabledTrackLeaks;

    public Pool(
        ILogger? logger,
        Func<T> createFunc,
        string? name,
        int initialCapacity = 0,
        bool isEnabledTrackLeaks = false)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfLessThan(initialCapacity, 0);

        Name = string.IsNullOrEmpty(name) ? GetType().Name : name;
        Name = name;
        Logger = logger;
        _poolReturnFunc = TryReturn;
        _createFunc = createFunc;
        _trackers = new ConditionalWeakTable<T, Tracker>();
        _availableInstances = new BlockingCollection<T>(new ConcurrentQueue<T>());
        _isEnabledTrackLeaks = isEnabledTrackLeaks;

        for (var i = 0; i < initialCapacity; i++)
        {
            var newInstance = _createFunc();
            if (newInstance == null)
            {
                throw new InvalidOperationException("createFunc returned a null instance.");
            }

            newInstance.Initialize(this, _poolReturnFunc);
            _availableInstances.Add(newInstance);
        }
    }

    public T? GetOrWait(TimeSpan? timeSpan = null)
    {
        if (IsDisposed)
        {
            return null;
        }

        if (_availableInstances.TryTake(out var availableNonBlockingInstance))
        {
            OnLeasedCore(availableNonBlockingInstance);
            return availableNonBlockingInstance;
        }

        var timeSpan2 = timeSpan ?? new TimeSpan(-1);

        T? availableInstanceBlocking;
        try
        {
            if (!_availableInstances.TryTake(out availableInstanceBlocking, timeSpan2))
            {
                return null;
            }
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        OnLeasedCore(availableInstanceBlocking);
        return availableInstanceBlocking;
    }

    public T? GetOrCreate()
    {
        if (IsDisposed)
        {
            return null;
        }

        try
        {
            if (_availableInstances.TryTake(out var availableNonBlockingInstance))
            {
                OnLeasedCore(availableNonBlockingInstance);
                return availableNonBlockingInstance;
            }
        }
        catch (ObjectDisposedException)
        {
            return null;
        }

        if (IsDisposed)
        {
            return null;
        }

        var newInstance = _createFunc();
        if (newInstance == null)
        {
            throw new InvalidOperationException("createFunc returned a null instance.");
        }

        LogPoolObjectCreated(Name, TypeName);
        newInstance.Initialize(this, _poolReturnFunc);
        OnLeasedCore(newInstance);

        return newInstance;
    }

    protected override void Dispose(bool isDisposing)
    {
        LogPoolDisposed(Name);

        _availableInstances.CompleteAdding();

        while (_availableInstances.TryTake(out var instance))
        {
            // ReSharper disable once SuspiciousTypeConversion.Global
            if (instance is IDisposable disposable)
            {
                disposable.Dispose();
            }

            OnDisposedCore(instance);
        }

        _availableInstances.Dispose();
    }

    protected virtual void OnLeased(T instance)
    {
    }

    protected virtual void OnReturned(T instance)
    {
    }

    protected virtual void OnDisposed(T instance)
    {
    }

    private void OnLeasedCore(T instance)
    {
        if (_isEnabledTrackLeaks)
        {
            if (_trackers.TryGetValue(instance, out var tracker))
            {
                tracker.UnDispose(Environment.StackTrace);
            }
            else
            {
#pragma warning disable CA2000
                _trackers.Add(instance, new Tracker(this, Environment.StackTrace));
#pragma warning restore CA2000
            }
        }

        LogPoolObjectLeased(Name, TypeName);
        OnLeased(instance);
    }

    private void OnReturnedCore(T instance)
    {
        if (_isEnabledTrackLeaks)
        {
            if (_trackers.TryGetValue(instance, out var tracker))
            {
                _trackers.Remove(instance);
                tracker.Dispose();
            }
        }

        LogPoolObjectReturned(Name, TypeName);
        OnReturned(instance);
    }

    private void OnDisposedCore(T instance)
    {
        if (_isEnabledTrackLeaks)
        {
            _trackers.Remove(instance);
        }

        OnDisposed(instance);
    }

    private bool TryReturn(T? instance)
    {
        if (IsDisposed || instance == null || instance.Pool != this)
        {
            return false;
        }

        instance.Reset();

        try
        {
            _availableInstances.Add(instance);
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        OnReturnedCore(instance);
        return true;
    }

    private sealed class Tracker : IDisposable
    {
        private string _stackTraceString;
        private bool _isDisposed;
        private readonly Pool<T> _pool;

        public Tracker(Pool<T> pool, string stackTraceString)
        {
            _pool = pool;
            _stackTraceString = stackTraceString;
        }

        public void Dispose()
        {
            _isDisposed = true;
            GC.SuppressFinalize(this);
        }

        public void UnDispose(string stackTraceString)
        {
            _stackTraceString = stackTraceString;
            _isDisposed = false;
            GC.ReRegisterForFinalize(this);
        }

        ~Tracker()
        {
            var isLeaked = !_pool.IsDisposed && !_isDisposed && !Environment.HasShutdownStarted;
            if (isLeaked)
            {
                _pool.LogPoolObjectLeaked(_pool.Name, TypeName, _stackTraceString);
            }
        }
    }

    [LoggerMessage(LogEventId.PoolDisposed, LogLevel.Debug, "Pool '{Name}' disposed.")]
    private partial void LogPoolDisposed(string? name);

    [LoggerMessage(LogEventId.PoolObjectCreated, LogLevel.Debug, "'{TypeName}' instance created by pool '{Name}'.")]
    private partial void LogPoolObjectCreated(string? name, string typeName);

    [LoggerMessage(LogEventId.PoolObjectLeased, LogLevel.Debug, "'{TypeName}' instance leased from pool '{Name}'.")]
    private partial void LogPoolObjectLeased(string? name, string typeName);

    [LoggerMessage(LogEventId.PoolObjectReturned, LogLevel.Debug, "'{TypeName}' instance returned to pool '{Name}'.")]
    private partial void LogPoolObjectReturned(string? name, string typeName);

    [LoggerMessage(LogEventId.PoolObjectLeaked, LogLevel.Warning, "'{TypeName}' instance leaked from pool '{Name}'! Leased from:\n{StackTraceString}")]
    private partial void LogPoolObjectLeaked(
        string? name,
        string typeName,
        string stackTraceString);
}
