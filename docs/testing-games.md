# Testing games

`bottlenoselabs.DnaEngine.Testing` plays your game from a test or a script. It sends the game input, steps it frame by frame, takes screenshots, and asks it things, and never shows a window. The game needs no changes, and can be a NativeAOT build. It's in the `bottlenoselabs.DnaEngine` package.

## A test project

Use `bottlenoselabs.Sdk.Tests`, and pin it in `global.json` with the same version as `bottlenoselabs.Sdk.GameApp`. The game is built with the tests, and the tests find it through an assembly attribute:

```xml
<Project Sdk="bottlenoselabs.Sdk.Tests">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="bottlenoselabs.DnaEngine" Version="$(BottlenoseLabsSdkVersion)" />
    <ProjectReference Include="../MyGame/MyGame.csproj" ReferenceOutputAssembly="false" OutputItemType="_GameAssembly" />
  </ItemGroup>

  <Target Name="_AddGamePath" AfterTargets="ResolveProjectReferences" BeforeTargets="GetAssemblyAttributes">
    <ItemGroup>
      <AssemblyMetadata Include="GamePath" Value="@(_GameAssembly->'%(FullPath)')" />
    </ItemGroup>
  </Target>

</Project>
```

```csharp
using System.Reflection;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Testing;

public sealed class GameTests
{
    private static readonly string GamePath = typeof(GameTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == "GamePath").Value!;

    [Fact]
    public void SpaceStartsTheGame()
    {
        using var game = GameDriver.Start(GamePath);
        game.Press(KeyboardKey.Space);
        game.Step(60);                              // One second in the game
        Assert.Equal("playing", game.SendCommand("state"));
    }
}
```

`state` is one of the game's [commands](games.md#commands-and-the-developer-menu), which a test, the developer menu and the command line run:

```csharp
// In your Application, which is partial
[DeveloperCommand("Whether the game is in its menu, playing, or over")]
private string State => _state;
```

## A script

To try something out, or to let an AI agent see what its change does, write a script and run it with `dotnet run play.cs`:

```csharp
#:package bottlenoselabs.DnaEngine@<version>
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Testing;

using var game = GameDriver.StartProject("src/cs/MyGame");  // Builds it first
game.KeyDown(KeyboardKey.W);
game.Step(30);                                  // Half a second in the game
game.KeyUp(KeyboardKey.W);
game.Step();
game.TakeScreenshot().SavePng("game.png");      // Look at it, then go on: add to the script and run it again
```

It goes the same way each time, so to find out where to click, take a screenshot, look at it, and add the next step.

## What it does

- **Time:** the game stands still until it's stepped. 1/60 of a second passes in the game with each frame, however long the frame takes, so it's much faster than playing.
- **Input:** keys, text, the mouse and its wheel, touch, pens, joysticks and gamepads. `Press`, `Click`, `Drag` and `Tap` step the frames they need. `KeyDown`, `MoveMouse` and others like them only arrive with the next frame. They're events, so SDL's functions that ask what's down now, such as `SDL_GetKeyboardState`, don't see them, except for joysticks and gamepads. `Keyboard.IsButtonDown` does. For a game with a mouse and a keyboard for each player, there's `ConnectMouse` and `ConnectKeyboard`. `DropFile` drops a file on the window. `GetRumble` on a gamepad says how the game lets it rumble.
- **The clipboard:** the game has one of its own, so the computer's stays as it is. `GetClipboardText` has what the game copied, and `SetClipboardText` is for what it pastes.
- **Sound:** nobody hears the game. Its sound takes as long as it does to hear it, however fast the game is stepped. To see what it plays, set the environment variables `SDL_AUDIO_DRIVER` to `disk` and `SDL_AUDIO_DISK_OUTPUT_FILE` to a file's path, in `GameDriverOptions.Environment`: SDL writes the samples to it.
- **Cameras:** the game only has those from `ConnectCamera`, with the images that the test gives them, so the computer's stay off.
- **The game's state:** `SendCommand` runs any of the game's commands, with its arguments, such as `game.SendCommand("level", "3")` to start at a level, and returns what it says. One that the game doesn't have, or that fails, throws, with why. The game doesn't log the commands that a test sends.
- **When it goes wrong:** the exception has the game's exit code and the last it wrote to the console.

## Tests that always go the same way

The same input gives the same game, as long as the game only depends on its input and its time. Otherwise a test passes one time and fails the next. In the game:

- **Time:** use the `deltaTime` that `OnUpdate` and `OnDraw` get. `Stopwatch` and `DateTime` go on in real time, also while the game stands still.
- **Random numbers:** use `Application.Random`. A test starts the game with the same seed each time: 0, or `GameDriverOptions.RandomSeed`. `Random.Shared` has another seed each time.
- **Other threads:** what they finish arrives in another frame each time. In tests, wait for it, such as for a level that's loaded in the background.
- **Saved games and settings:** check `Application.IsTesting` to leave those of whoever runs the test alone. The engine does so for its [log file](games.md#log-files): a game that a test runs has none.

In the test:

- **Wait with `StepUntil`** for what happens in the game. It counts time in the game. `WaitUntil` goes no faster than real time, so only use it for what happens outside of the game, such as a file that's cooked.
- **Check the game's state instead of pixels,** which aren't quite the same on each GPU. Compare screenshots only with others from the same run, such as before and after a key is pressed, not with a saved picture.

## Replaying a play test

A test can replay a [recording of what a player did](games.md#recording-what-the-player-does), such as in a play test that went wrong, to check the game's state after it, or to debug the game there:

```csharp
var options = new GameDriverOptions { ReplayInputPath = "Recordings/StuckDoor.dnainput" };
using var game = GameDriver.Start(GamePath, options);
game.Replay();                                  // All of it, as fast as the game can
Assert.Equal("room 4", game.SendCommand("room"));
```

Until the recording ends, each frame that's stepped is one of the recording, with its time and its input, and `IsReplayingInput` is `true`. The game's texts are in the language that the player saw, not the test's first language. `Replay` plays the rest of it, and `Step` a frame at a time, such as to take screenshots in between. After that, the game is the test's, as usual. A recording of a play test that an exception ended ends with that exception again: `Replay` throws, with what the game wrote to the console.

Commit the recording with the test. It isn't text: the `.gitattributes` of the game template has `*.dnainput binary`, so that Git never changes it. Add that line to a game's `.gitattributes` if it doesn't have it. Another version of the game can go differently with the same input, so record it again when the game changes what the test is about.

## In CI

Set the environment variable `SDL_VIDEODRIVER` to `dummy`: CI runners have no display. Games that draw with a window's `Renderer` run there. Those with the engine's GPU API need a GPU, so skip their tests in CI.
