// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Models3D.Gltf;
using static bottlenoselabs.SDL.Interop;

// Reads an asset from next to the executable, to check that the SDK copied the Assets folder
var assetFilePath = Path.Combine(AppContext.BaseDirectory, "Assets", "Text", "hello.txt");
Console.WriteLine(File.ReadAllText(assetFilePath).Trim());

// A vertex layout from [GpuVertex]: the package's source generator must run, and NativeAOT must keep what it generated
using (var pipelineOptions = new GpuGraphicsPipelineOptions())
{
    pipelineOptions.SetVertexAttributes<TestVertex>();
    if (pipelineOptions.VertexInputState.VertexAttributeCount != 2)
    {
        Console.Error.WriteLine($"SetVertexAttributes found {pipelineOptions.VertexInputState.VertexAttributeCount} vertex elements in TestVertex instead of 2.");
        return 1;
    }

    Console.WriteLine("Vertex attributes: 2");
}

// The engine's package: a vertex layout from its 3D models, and whether the native ImGui library is there. It is in Debug, but in
// Release only with IsEnabledImGui
using (var pipelineOptions = new GpuGraphicsPipelineOptions())
{
    pipelineOptions.SetVertexAttributes<GpuModelVertex>();
    Console.WriteLine($"Model vertex attributes: {pipelineOptions.VertexInputState.VertexAttributeCount}");
}

Console.WriteLine($"ImGui: {bottlenoselabs.ImGui.Interop.TryInitialize()}");

// The package for text: its native library loads, with SDL from the other package
if (!bottlenoselabs.SDL.Ttf.Interop.TryInitialize() || !bottlenoselabs.SDL.Ttf.Interop.TTF_Init())
{
    Console.Error.WriteLine("SDL_ttf didn't start.");
    return 1;
}

Console.WriteLine($"SDL_ttf: {bottlenoselabs.SDL.Ttf.Interop.TTF_Version()}");
bottlenoselabs.SDL.Ttf.Interop.TTF_Quit();

// Runs SDL, to check that the SDK brought in the bindings and the native library: opens a window, draws a few frames, and exits.
// Set SDL_VIDEODRIVER=dummy to run without a display, as CI does
using var game = new TestGame();

// Commands of [GameCommand] and [DeveloperCommand]: the package's source generator must run, and NativeAOT must keep what it made. A
// developer command is in Debug, but in Release only with IsEnabledImGui, and NativeAOT leaves out its code where it isn't
if (!game.Commands.TryRun("greet", out var greeting))
{
    Console.Error.WriteLine($"The game command didn't run: {greeting}");
    return 1;
}

Console.WriteLine($"Game command: {greeting}");
Console.WriteLine($"Developer commands: {Commands.IsEnabledDeveloperCommands}, hello: {game.Commands.TryGet("hello", out _)}");

// A cooked asset (Assets/Cooked/Text/cooked.txt in the project): from the project's Assets/Cooked in Debug, with hot reload, and
// from Assets/ next to the executable in Release
Console.WriteLine($"Assets: {game.Assets.Directory}, hot reload: {game.Assets.IsHotReloadEnabled}");
Console.WriteLine(File.ReadAllText(game.Assets.GetFullPath("Text/cooked.txt")).Trim());

game.Run();
if (game.FramesDrawn != TestGame.FramesToDraw)
{
    Console.Error.WriteLine($"Drew {game.FramesDrawn} frames instead of {TestGame.FramesToDraw}.");
    return 1;
}

// The engine's log file is closed with the game. GameTests runs the game too, and a game that a test runs has none
var isTesting = game.IsTesting;
var logFilePath = game.LogFilePath;
game.Dispose();
if (isTesting ? logFilePath != null : !IsLogFileRight(logFilePath))
{
    Console.Error.WriteLine($"The game's log file is wrong: {logFilePath ?? "none"}.");
    return 1;
}

return 0;

// The log file of this run is in Logs, in the folder for whoever runs the game that's named after the project, and says what ran and
// that it exited. It's deleted, with the two folders if they're empty, so that nothing is left behind on the computer of who runs this
static bool IsLogFileRight(string? path)
{
    if (path == null)
    {
        Console.Error.WriteLine("The game has no log file.");
        return false;
    }

    var directory = Path.GetDirectoryName(path)!;
    var gameDirectory = Path.GetDirectoryName(directory)!;
    var text = File.ReadAllText(path);
    File.Delete(path);
    foreach (var folder in new[] { directory, gameDirectory })
    {
        if (!Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
        }
    }

    var isInTheGamesFolder = Path.GetFileName(directory) == "Logs" && Path.GetFileName(gameDirectory) == "GameApp";
    var hasTheRun = text.StartsWith("Application: GameApp ", StringComparison.Ordinal) &&
                    text.Contains(" info DnaEngine: 2D renderer: ", StringComparison.Ordinal) &&
                    text.TrimEnd().EndsWith(" info DnaEngine: The application exited.", StringComparison.Ordinal);
    if (!isInTheGamesFolder || !hasTheRun)
    {
        Console.Error.WriteLine($"The log file {path} isn't where or what it should be:\n{text}");
        return false;
    }

    Console.WriteLine($"Log file: {Path.Combine("GameApp", "Logs", Path.GetFileName(path))}");
    return true;
}

/// <summary>
///     Opens a window, draws <see cref="FramesToDraw" /> frames, and exits.
/// </summary>
internal sealed partial class TestGame : Application
{
    public const int FramesToDraw = 10;

    private Window _window = null!;

    public int FramesDrawn { get; private set; }

    // For GameTests
    [GameCommand("How many frames the game drew", Name = "frames")]
    private int Frames => FramesDrawn;

    protected override void OnStart()
    {
        using var options = new WindowOptions { Title = "GameApp", IsEnabledCreateRenderer = true };
        _window = CreateWindow(options);

        var version = SDL_GetVersion();
        var videoDriver = CString.ToString(SDL_GetCurrentVideoDriver());
        Console.WriteLine(
            $"SDL {version / 1000000}.{version / 1000 % 1000}.{version % 1000}, video driver '{videoDriver}'.");
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var renderer = _window.Renderer!;
        renderer.DrawColor = Rgba8U.CornflowerBlue;
        renderer.Clear();
        renderer.Present();

        FramesDrawn++;
        if (FramesDrawn == FramesToDraw)
        {
            Exit();
        }
    }

    protected override void OnExit()
    {
        _window.Dispose();
        Console.WriteLine($"Drew {FramesDrawn} frames.");
    }

    // Its text is in every build
    [GameCommand("Greets whoever plays the game")]
    private static string Greet()
    {
        return "Hello from a game command.";
    }

    // Its text is only in builds with developer commands: test.sh looks for it
    [DeveloperCommand("Greets whoever makes the game")]
    private static string Hello()
    {
        return "Hello from a developer command.";
    }
}

/// <summary>
///     A vertex with a position and a color, for checking <see cref="GpuGraphicsPipelineOptions.SetVertexAttributes{TVertex}" />.
/// </summary>
[GpuVertex]
internal readonly partial struct TestVertex(System.Numerics.Vector3 position, Rgba8U color)
{
    public readonly System.Numerics.Vector3 Position = position;
    public readonly Rgba8U Color = color;
}
