// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Models3D.Gltf;
using static bottlenoselabs.SDL.Interop;

var assetFilePath = Path.Combine(AppContext.BaseDirectory, "Assets", "Text", "hello.txt");
Console.WriteLine(File.ReadAllText(assetFilePath).Trim());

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

using (var pipelineOptions = new GpuGraphicsPipelineOptions())
{
    pipelineOptions.SetVertexAttributes<GpuModelVertex>();
    Console.WriteLine($"Model vertex attributes: {pipelineOptions.VertexInputState.VertexAttributeCount}");
}

Console.WriteLine($"ImGui: {bottlenoselabs.ImGui.Interop.TryInitialize()}");

if (!bottlenoselabs.SDL.Ttf.Interop.TryInitialize() || !bottlenoselabs.SDL.Ttf.Interop.TTF_Init())
{
    Console.Error.WriteLine("SDL_ttf didn't start.");
    return 1;
}

Console.WriteLine($"SDL_ttf: {bottlenoselabs.SDL.Ttf.Interop.TTF_Version()}");
bottlenoselabs.SDL.Ttf.Interop.TTF_Quit();

using var game = new TestGame { IsCrashing = args.Contains("--crash") };
Console.WriteLine($"Entities: {Entities.Check(game.World)}");

var greeting = game.Commands.Run("greet");
if (greeting.IsProblem)
{
    Console.Error.WriteLine($"The game command didn't run: {greeting.Problem.Message}");
    return 1;
}

Console.WriteLine($"Game command: {greeting.Output}");
Console.WriteLine($"Developer commands: {Commands.IsEnabledDeveloperCommands}, hello: {game.Commands.TryGet("hello", out _)}");

Console.WriteLine($"Assets: {game.Assets.Directory}, hot reload: {game.Assets.IsHotReloadEnabled}");
Console.WriteLine(File.ReadAllText(game.Assets.GetFullPath("Text/cooked.txt")).Trim());

var runResult = game.Run();
if (runResult.IsError)
{
    Console.Error.WriteLine($"The game didn't run: {runResult.Error.Message}");
    return 1;
}

if (game.FramesDrawn != TestGame.FramesToDraw)
{
    Console.Error.WriteLine($"Drew {game.FramesDrawn} frames instead of {TestGame.FramesToDraw}.");
    return 1;
}

var isTesting = game.IsTesting;
var logFilePath = game.LogFilePath;
game.Dispose();
if (isTesting ? logFilePath != null : !IsLogFileRight(logFilePath))
{
    Console.Error.WriteLine($"The game's log file is wrong: {logFilePath ?? "none"}.");
    return 1;
}

return 0;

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

internal sealed partial class TestGame : Application
{
    public const int FramesToDraw = 10;

    private const nint NativeCrashAddress = 8;

    private Window _window = null!;

    public int FramesDrawn { get; private set; }

    public bool IsCrashing { get; init; }

    [GameCommand("How many frames the game drew", Name = "frames")]
    private int Frames => FramesDrawn;

    protected override void OnStart()
    {
        using var options = new WindowOptions { Title = "GameApp", IsEnabledCreateRenderer = true };
        var windowResult = CreateWindow(options);
        if (!windowResult.TryGetValue(out var window))
        {
            Console.Error.WriteLine($"The window wasn't created: {windowResult.Error.Message}");
            Exit();
            return;
        }

        _window = window;

        var version = SDL_GetVersion();
        var videoDriver = CString.ToString(SDL_GetCurrentVideoDriver());
        Console.WriteLine(
            $"SDL {version / 1000000}.{version / 1000 % 1000}.{version % 1000}, video driver '{videoDriver}'.");

        if (IsCrashing)
        {
            CrashNatively();
        }
    }

    private static unsafe void CrashNatively()
    {
        ((delegate* unmanaged<void>)NativeCrashAddress)();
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
        _window?.Dispose();
        Console.WriteLine($"Drew {FramesDrawn} frames.");
    }

    [GameCommand("Greets whoever plays the game")]
    private static string Greet()
    {
        return "Hello from a game command.";
    }

    [DeveloperCommand("Greets whoever makes the game")]
    private static string Hello()
    {
        return "Hello from a developer command.";
    }
}

[GpuVertex]
internal readonly partial struct TestVertex(System.Numerics.Vector3 position, Rgba8U color)
{
    public readonly System.Numerics.Vector3 Position = position;
    public readonly Rgba8U Color = color;
}
