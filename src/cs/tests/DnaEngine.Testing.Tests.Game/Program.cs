// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

if (args is ["text", var assetsDirectory])
{
    using var options = new ApplicationOptions { AssetsDirectory = assetsDirectory };
    using var textGame = new TextGame(options);
    return textGame.Run().IsError ? 1 : 0;
}

if (args is ["matrices" or "textures" or "storage" or "fragment-storage" or "fragments" or "compute" or "compute-textures", var shaderPath])
{
    using ShaderGame shaderGame = args[0] switch
    {
        "matrices" => new MatrixGame(shaderPath),
        "textures" => new TextureGame(shaderPath),
        "storage" => new StorageGame(shaderPath),
        "fragment-storage" => new FragmentStorageGame(shaderPath),
        "compute" => new ComputeGame(shaderPath),
        "compute-textures" => new ComputeTextureGame(shaderPath),
        _ => new FragmentGame(shaderPath)
    };
    return shaderGame.Run().IsError ? 1 : 0;
}

using var gameOptions = new ApplicationOptions();
if (Environment.GetEnvironmentVariable("DNAENGINE_TESTS_LOG_DIRECTORY") is { Length: > 0 } logDirectory)
{
    gameOptions.IsEnabledLogFile = true;
    gameOptions.LogDirectory = logDirectory;
}

using var game = new TestGame(args[0], isFailing: args is [_, "fail"], gameOptions);

AppDomain.CurrentDomain.UnhandledException += (_, _) => Environment.Exit(70);
return game.Run().IsError ? 1 : game.ExitCode;
