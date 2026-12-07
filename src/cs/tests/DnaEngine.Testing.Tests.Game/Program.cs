// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Arguments: how to draw ("renderer", "surface" or "gpu"), and optionally "fail" to fail while starting. Or "matrices", "textures",
// "storage", "fragments", "compute" or "compute-textures", and the path of the cooked shader with that name. Or "text", and the folder
// with the cooked font. With the environment variable DNAENGINE_TESTS_LOG_DIRECTORY, the first ones write a log file in that folder
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

if (args is ["text", var assetsDirectory])
{
    using var options = new ApplicationOptions { AssetsDirectory = assetsDirectory };
    using var textGame = new TextGame(options);
    textGame.Run();
    return 0;
}

if (args is ["matrices" or "textures" or "storage" or "fragments" or "compute" or "compute-textures", var shaderPath])
{
    using ShaderGame shaderGame = args[0] switch
    {
        "matrices" => new MatrixGame(shaderPath),
        "textures" => new TextureGame(shaderPath),
        "storage" => new StorageGame(shaderPath),
        "compute" => new ComputeGame(shaderPath),
        "compute-textures" => new ComputeTextureGame(shaderPath),
        _ => new FragmentGame(shaderPath)
    };
    shaderGame.Run();
    return 0;
}

// A test has none unless it asks
using var gameOptions = new ApplicationOptions();
if (Environment.GetEnvironmentVariable("DNAENGINE_TESTS_LOG_DIRECTORY") is { Length: > 0 } logDirectory)
{
    gameOptions.IsEnabledLogFile = true;
    gameOptions.LogDirectory = logDirectory;
}

using var game = new TestGame(args[0], isFailing: args is [_, "fail"], gameOptions);

// After the engine's own, which writes the exception to the log file. It exits, so that the operating system doesn't report a crash to
// whoever runs the tests
AppDomain.CurrentDomain.UnhandledException += (_, _) => Environment.Exit(70);
game.Run();
return game.ExitCode;
