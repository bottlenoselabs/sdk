// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Arguments: how to draw ("renderer", "surface" or "gpu"), and optionally "fail" to fail while starting. Or "matrices", "textures",
// "storage", "fragments", "compute" or "compute-textures", and the path of the cooked shader with that name. Or "text", and the folder
// with the cooked font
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

using var game = new TestGame(args[0], isFailing: args is [_, "fail"]);
game.Run();
return game.ExitCode;
