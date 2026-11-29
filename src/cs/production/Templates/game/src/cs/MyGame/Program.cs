// Start here. Files you put in the Assets folder next to this file are copied next to the executable.
using Microsoft.Extensions.Logging;
using MyGame;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.SDL.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options);
game.Run();
