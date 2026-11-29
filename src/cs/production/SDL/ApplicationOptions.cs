// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.SDL;

#pragma warning disable CA1815

/// <summary>
///     Parameters for creating an <see cref="Application" />.
/// </summary>
[PublicAPI]
public sealed class ApplicationOptions : BaseOptions
{
    /// <summary>
    ///     Gets or sets the <see cref="ILoggerFactory" /> instance used for creating loggers. If <c>null</c>, nothing is
    ///     logged: pass a factory with a logging provider, such as the console one from the
    ///     <c>Microsoft.Extensions.Logging.Console</c> package, to see SDL's warnings and errors.
    /// </summary>
    public ILoggerFactory? LoggerFactory { get; set; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ApplicationOptions" /> class.
    /// </summary>
    /// <param name="allocator">
    ///     The allocator to use for temporary interoperability allocations. If <c>null</c>, a
    ///     <see cref="ArenaNativeAllocator" /> is used with a capacity of 1 KB.
    /// </param>
    public ApplicationOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
        LoggerFactory ??= NullLoggerFactory.Instance;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
    }
}
