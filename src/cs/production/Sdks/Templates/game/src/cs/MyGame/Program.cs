// Start here. Put the game's assets in Assets/Raw next to this file: Assetyard cooks them into Assets/Cooked (see README.md).
using Microsoft.Extensions.Logging;
using MyGame;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
using var options = new bottlenoselabs.DnaEngine.ApplicationOptions { LoggerFactory = loggerFactory };
using var game = new Game(options);
game.Run();
