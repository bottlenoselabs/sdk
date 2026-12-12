// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Metropolis;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions
{
    LoggerFactory = loggerFactory,
    Memory = { EntitiesBudget = 768 * bottlenoselabs.DnaEngine.MemoryOptions.Megabyte }
};
using var game = new Game(options);
return game.Run().IsError ? 1 : game.ExitCode;
