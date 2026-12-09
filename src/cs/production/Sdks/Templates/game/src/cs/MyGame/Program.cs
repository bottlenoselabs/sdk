using Microsoft.Extensions.Logging;
using MyGame;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options);
game.Run();
