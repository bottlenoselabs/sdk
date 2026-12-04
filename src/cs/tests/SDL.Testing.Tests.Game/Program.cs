// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Arguments: how to draw ("renderer", "surface" or "gpu"), and optionally "fail" to fail while starting. Or "matrices" or "textures",
// and the path of the cooked Matrices.shader or Textures.shader
using bottlenoselabs.SDL.Testing.Tests.Game;

if (args is ["matrices" or "textures", var shaderPath])
{
    using ShaderGame shaderGame = args[0] == "matrices" ? new MatrixGame(shaderPath) : new TextureGame(shaderPath);
    shaderGame.Run();
    return 0;
}

using var game = new TestGame(args[0], isFailing: args is [_, "fail"]);
game.Run();
return game.ExitCode;
